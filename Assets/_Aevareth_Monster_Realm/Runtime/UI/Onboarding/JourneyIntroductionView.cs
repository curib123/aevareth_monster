using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Plays authored cinematic shots and lets its caller own completion.</summary>
    public sealed class JourneyIntroductionView : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private JourneyCinematicSequence _opening, _ending;
        [SerializeField] private GameObject _film, _arrival, _failure;
        [SerializeField] private Image _environment, _landmark, _companion, _scrim, _arrivalBackdrop, _inputBackdrop;
        [SerializeField] private JourneyStarfield _particles;
        [SerializeField] private MapElementGraphic _arrivalElement;
        [SerializeField] private Text _title, _caption, _arrivalTitle, _arrivalChapter, _error;
        [SerializeField] private CanvasGroup _arrivalFade;
        [SerializeField] private Button _retry, _continue;
        private JourneyCinematicSequence _sequence;
        private Sprite _hero, _starter;
        private Action _completed;
        private Func<bool> _canPlay;
        private Action<float> _camera;
        private float _elapsed, _arrivalSeconds;
        private double _lastTick;
        private int _shotIndex;
        private string _arrivalSound;
        private bool _playing, _finished, _paused, _focusLost, _arriving;

        internal static JourneyIntroductionView MusicPresentation { get; private set; }
        internal string MusicCue => _sequence != null ? _sequence.Music : null;
        public bool IsPlaying => _playing;
        public bool CanAdvancePresentation => _playing && !_paused && !_focusLost && (_canPlay == null || _canPlay());
        public bool HasFinished => _finished;
        public float PlaybackSeconds => _elapsed;
        public float TotalDurationSeconds => _arriving ? _arrivalSeconds : (_sequence != null ? _sequence : _opening)?.Duration ?? 0;
        internal bool IsAuthored => _opening != null && _ending != null && _film != null && _arrival != null;

        public void Play(Action completed, Func<bool> canPlay, Sprite hero = null, Sprite starter = null, bool ending = false)
        {
            _arriving = false;
            _sequence = ending ? _ending : _opening;
            _hero = hero;
            _starter = starter;
            Begin(completed, canPlay);
        }

        internal void PlayArrival(string world, string chapter, MapElement element, float seconds, string sound,
            Action<float> camera, Action completed, Func<bool> canPlay)
        {
            _sequence = null;
            _arriving = true;
            _arrivalSeconds = Mathf.Clamp(seconds, 2f, 4f);
            _arrivalSound = sound;
            _camera = camera;
            _arrivalTitle.text = world;
            _arrivalChapter.text = chapter;
            _arrivalElement.Element = element;
            _arrivalElement.color = MapElementGraphic.ElementColor(element);
            Begin(completed, canPlay);
        }

        private void Begin(Action completed, Func<bool> canPlay)
        {
            _focusLost = Application.isPlaying && !Application.isFocused;
            _completed = completed;
            _canPlay = canPlay;
            _elapsed = 0;
            _shotIndex = -1;
            _lastTick = Time.realtimeSinceStartupAsDouble;
            _finished = false;
            _playing = true;
            gameObject.SetActive(true);
            _failure.SetActive(false);
            _film.SetActive(!_arriving);
            _arrival.SetActive(_arriving);
            _inputBackdrop.color = _arriving ? Color.clear : new Color(.025f, .046f, .074f);
            _continue.gameObject.SetActive(true);
            _continue.interactable = true;
            if (!_arriving && !string.IsNullOrEmpty(MusicCue)) MusicPresentation = this;
            RenderFrame(0);
            CommerceUi.Focus(_continue);
        }

        private void OnEnable()
        {
            _retry?.onClick.AddListener(Retry);
            _continue?.onClick.AddListener(Continue);
        }

        private void OnDisable()
        {
            _retry?.onClick.RemoveListener(Retry);
            _continue?.onClick.RemoveListener(Continue);
            _playing = false;
            if (MusicPresentation == this) MusicPresentation = null;
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            _lastTick = Time.realtimeSinceStartupAsDouble;
        }

        private void OnApplicationFocus(bool focused)
        {
            _focusLost = !focused;
            _lastTick = Time.realtimeSinceStartupAsDouble;
        }

        private void Update() => AdvancePresentation(Time.realtimeSinceStartupAsDouble);

        private void AdvancePresentation(double now)
        {
            float delta = (float)Math.Max(0, now - _lastTick);
            _lastTick = now;
            if (!CanAdvancePresentation) return;
            float duration = TotalDurationSeconds;
            _elapsed = Mathf.Min(duration, _elapsed + delta);
            RenderFrame(duration > 0 ? _elapsed / duration : 1);
            if (_elapsed >= duration) Finish();
        }

        public void Continue()
        {
            if (CanAdvancePresentation) Finish();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (!CanAdvancePresentation) return;
            Continue();
            eventData.Use();
        }

        private void Finish()
        {
            if (!_playing || _finished) return;
            _playing = false;
            _finished = true;
            _continue.interactable = false;
            var completed = _completed;
            _completed = null;
            completed?.Invoke();
        }

        private void RenderFrame(float normalized)
        {
            bool still = AevarethUiPreferences.ReducedMotion;
            if (_arriving)
            {
                _arrivalFade.alpha = still ? 1 : Mathf.Clamp01((1 - normalized) * 4f);
                _arrivalBackdrop.color = new Color(.015f, .04f, .045f, still ? 0 : .45f * (1 - normalized));
                _camera?.Invoke(still ? 1 : normalized);
                if (_shotIndex < 0)
                {
                    _shotIndex = 0;
                    PlaySound(_arrivalSound);
                }
                return;
            }

            var sequence = _sequence != null ? _sequence : _opening;
            if (sequence == null || sequence.Shots.Length == 0 || _environment == null) return;
            float time = Mathf.Min(sequence.Duration - .001f, Mathf.Clamp01(normalized) * sequence.Duration);
            for (int index = 0; index < sequence.Shots.Length; index++)
            {
                var shot = sequence.Shots[index];
                if (shot == null) continue;
                float duration = Mathf.Max(.5f, shot.Seconds);
                if (time < duration)
                {
                    SampleShot(shot, index, Mathf.Clamp01(time / duration), still);
                    return;
                }
                time -= duration;
            }
        }

        private void SampleShot(JourneyCinematicSequence.Shot shot, int index, float phase, bool still)
        {
            if (_shotIndex != index)
            {
                _shotIndex = index;
                SetArt(_environment, shot.Environment, Color.white);
                SetArt(_landmark, shot.ShowFirstBond && _hero != null ? _hero : shot.Landmark,
                    shot.Silhouette ? new Color(.09f, .13f, .24f) : Color.white);
                SetArt(_companion, shot.ShowFirstBond && _starter != null ? _starter : shot.Companion,
                    shot.Silhouette ? new Color(.14f, .19f, .30f) : Color.white);
                _title.text = shot.Heading;
                _caption.text = shot.Caption;
                _particles.color = shot.Light;
                PlaySound(shot.Sound);
            }

            float motion = still || shot.Motion == JourneyCinematicSequence.HeroMotion.Still ? 0 : Mathf.SmoothStep(0, 1, phase);
            float advance = shot.Motion == JourneyCinematicSequence.HeroMotion.Approach ? .14f : .075f;
            _environment.rectTransform.localScale = Vector3.one * (1 + motion * advance);
            _environment.rectTransform.anchoredPosition = new Vector2(-34, 13) * motion;
            _landmark.rectTransform.localScale = Vector3.one * (1 + .055f * motion);
            _particles.rectTransform.anchoredPosition = new Vector2(40, 70) * motion;
            bool calm = still || AevarethUiPreferences.ReducedFlash;
            float transition = calm ? 0f : Mathf.Max(1 - phase * 8, (phase - .83f) * 5);
            _scrim.color = new Color(.02f, .045f, .065f, .17f + .38f * transition);
        }

        private void PlaySound(string cue)
        {
            if (_playing && !string.IsNullOrWhiteSpace(cue)) AevarethUiRuntime.PlayCue(cue);
        }

        private static void SetArt(Image image, Sprite sprite, Color tint)
        {
            image.sprite = sprite;
            image.enabled = sprite != null;
            image.color = tint;
            if (sprite != null && image.TryGetComponent<AspectRatioFitter>(out var fitter))
                fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        }

        public void ShowSaveError(string message)
        {
            _playing = false;
            _finished = true;
            _film.SetActive(false);
            _arrival.SetActive(false);
            _inputBackdrop.color = new Color(.025f, .046f, .074f);
            _failure.SetActive(true);
            _error.text = message;
            _continue.gameObject.SetActive(false);
            CommerceUi.Focus(_retry);
        }

        public void ShowRecovery(string message, Action retry)
        {
            _completed = retry;
            gameObject.SetActive(true);
            ShowSaveError(message);
        }

        private void Retry()
        {
            if (_finished) _completed?.Invoke();
        }

#if UNITY_EDITOR
        public void Preview(float normalized, bool ending, Sprite hero, Sprite starter)
        {
            _arriving = false;
            _sequence = ending ? _ending : _opening;
            _hero = hero;
            _starter = starter;
            _shotIndex = -1;
            _film.SetActive(true);
            _arrival.SetActive(false);
            _inputBackdrop.color = new Color(.025f, .046f, .074f);
            _failure.SetActive(false);
            gameObject.SetActive(true);
            RenderFrame(normalized);
        }
#endif
    }
}
