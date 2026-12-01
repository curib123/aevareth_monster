using System;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Authored first-world dialogue and optional play-along movement guidance.</summary>
    public sealed class FirstWorldTutorialView : MonoBehaviour
    {
        [SerializeField] private StoryDialogueView _dialogue;
        [Serializable]
        private struct MovementLesson
        {
            public PlatformerMotor.Movement Action;
            public string Id, Touch, Keyboard;
            [Tooltip("Where the lesson points: the arrow's target, or where the swipe starts.")] public RectTransform Highlight;
            [Tooltip("When set, the lesson demonstrates a swipe from Highlight to here instead of pointing an arrow.")] public RectTransform SwipeTo;
        }

        [SerializeField] private GameObject _movementPanel;
        [SerializeField] private Text _movementLabel;
        [SerializeField] private Button _skipMovement;
        [SerializeField] private TutorialArrowPresenter _movementArrow;
        [SerializeField] private TutorialSwipePresenter _movementSwipe;
        [SerializeField] private MovementLesson[] _movementLessons = Array.Empty<MovementLesson>();
        private const string SkippedMovement = "verdant-movement-skipped";
        private WorldMapScreen _owner;
        private WorldSession _world;
        private PlatformerTouchControls _controls;
        private PlatformerMotor.Movement _savedMovement;
        private bool _movementDismissed;
        private float _nextMovementSave;
        private int _displayedLesson = -1;
        private Action<int> _advance;
        private int _page;
        public int Page => _page;
        public bool IsDialogueVisible => _dialogue != null && _dialogue.IsOpen;
        public static readonly string[] Pages = {
            "{player}, welcome to Verdant Reach. Your bond with {starter} is the first light of a new journey.",
            "Tap the left or right side to walk. Hold or tap quickly to run, swipe sideways to slide, and tap above your character's head to jump. Conversations, encounters and chests open when you reach them. Progress saves after each interaction.",
            "Open Journal to review your quests, camps and clues. Choose Visit for directions to an available destination, then walk there. New realms appear on the Atlas when unlocked; some are still being prepared.",
            "Your companions recover automatically at Home. The Journal keeps saved clues, and the Codex records discoveries. Your next encounter will explain battle controls when you need them." };

        public void Present(int page, string player, string starter, Sprite guide, Action<int> advance)
        {
            _page = page; _advance = advance; gameObject.SetActive(true);
            _dialogue.Open(_dialogue.Resolve("tutorial/" + page, "Lira", guide, Pages[Mathf.Clamp(page, 0, Pages.Length - 1)]),
                () => { _advance?.Invoke(_page); return false; }, player, starter);
        }
        public void ShowSaveError(string message) => _dialogue.ShowError(message);

        internal void BindMovement(WorldMapScreen owner, PlatformerTouchControls controls)
        {
            _owner = owner;
            _world = owner != null ? owner.GetVerdantTutorialSession() : null;
            _controls = controls;
            _savedMovement = PlatformerMotor.Movement.None;
            _movementDismissed = _world == null || _world.HasAdventurePresentation(SkippedMovement);
            if (_movementDismissed) return;
            foreach (var lesson in _movementLessons)
                if (_world.HasAdventurePresentation(lesson.Id)) _savedMovement |= lesson.Action;
        }

        private void OnEnable()
        {
            if (_skipMovement != null) _skipMovement.onClick.AddListener(SkipMovement);
        }

        private void OnDisable()
        {
            if (_skipMovement != null) _skipMovement.onClick.RemoveListener(SkipMovement);
            SetMovementHint(-1);
        }

        private void Update()
        {
            if (_movementPanel == null || _controls == null) return;
            var profile = AppRoot.Instance?.SavedProfile;
            if (_movementDismissed || _owner == null || !_owner.IsPlatformerOpen || _owner.IsLoading ||
                _owner.IsTravelling || _owner.IsModalOpen || GildedLoadingScreen.IsVisible ||
                profile?.OnboardingStage != JourneyOnboardingStage.Complete)
            {
                SetMovementHint(-1);
                return;
            }
            bool cue = false;
            for (int i = 0; i < _movementLessons.Length; i++)
            {
                var lesson = _movementLessons[i];
                if ((_savedMovement & lesson.Action) != 0 || (_controls.PerformedMovement & lesson.Action) == 0 ||
                    Time.unscaledTime < _nextMovementSave) continue;
                if (!_world.TryAcknowledgeAdventurePresentation(lesson.Id))
                {
                    _nextMovementSave = Time.unscaledTime + 2f;
                    break;
                }
                _savedMovement |= lesson.Action;
                cue = true;
            }
            for (int i = 0; i < _movementLessons.Length; i++)
                if ((_savedMovement & _movementLessons[i].Action) == 0)
                {
                    if (cue) AevarethUiRuntime.PlayCue("sfx_tutorial_target");
                    SetMovementHint(i);
                    return;
                }
            if (cue) AevarethUiRuntime.PlayCue("sfx_tutorial_complete");
            SetMovementHint(-1);
            _movementDismissed = true;
        }

        private void SkipMovement()
        {
            _world?.TryAcknowledgeAdventurePresentation(SkippedMovement);
            _movementDismissed = true;
            SetMovementHint(-1);
        }

        private void SetMovementHint(int index)
        {
            if (_movementPanel == null || _displayedLesson == index) return;
            _displayedLesson = index;
            _movementPanel.SetActive(index >= 0);
            if (index < 0)
            {
                _movementArrow?.Hide();
                _movementSwipe?.Hide();
                return;
            }
            var lesson = _movementLessons[index];
            _movementLabel.text = Keyboard.current != null ? lesson.Keyboard : lesson.Touch;
            var target = lesson.Highlight != null && lesson.Highlight.gameObject.activeInHierarchy ? lesson.Highlight : null;
            // A tap lesson points at where to tap; a swipe lesson shows the swipe itself, since an arrow cannot say which way to slide.
            if (_movementSwipe != null && lesson.SwipeTo != null)
            {
                _movementArrow?.Hide();
                _movementSwipe.Show(target, lesson.SwipeTo);
                return;
            }
            _movementSwipe?.Hide();
            _movementArrow?.Show(target);
        }
    }
}
