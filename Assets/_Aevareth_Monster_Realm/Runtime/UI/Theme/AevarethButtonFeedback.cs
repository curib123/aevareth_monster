using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Cosmetic feedback on the native Button event; never invokes an input action.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class AevarethButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private AevarethUiTheme _theme;
        [SerializeField] private AevarethUiAudio _audio;
        [SerializeField] private string _cue = "ui_click";
        private Button _button;
        private Button _boundButton;
        private Coroutine _motion;
        private Vector3 _originalScale;
        private bool _hasOriginalScale;
        private bool _selected;
        private bool _pressed;

        public void Configure(AevarethUiTheme theme, AevarethUiAudio audio, string cue = "ui_click")
        {
            _theme = theme;
            _audio = audio;
            _cue = cue;
            CacheButton();
            if (isActiveAndEnabled) Bind();
        }

        private void Awake() => CacheButton();

        private void OnEnable()
        {
            CacheButton();
            Bind();
        }

        private void OnDisable()
        {
            Unbind();
            StopMotion();
            RestoreScale();
            _selected = _pressed = false;
        }

        private void CacheButton()
        {
            if (_button == null) _button = GetComponent<Button>();
            if (_hasOriginalScale) return;
            _originalScale = transform.localScale;
            _hasOriginalScale = true;
        }

        private void Bind()
        {
            Unbind();
            _boundButton = _button;
            if (_boundButton != null) _boundButton.onClick.AddListener(Clicked);
        }

        private void Unbind()
        {
            if (_boundButton != null) _boundButton.onClick.RemoveListener(Clicked);
            _boundButton = null;
        }

        private bool CanRespond => isActiveAndEnabled && _button != null &&
            _button.IsActive() && _button.IsInteractable();
        private bool OwnsScale => _hasOriginalScale && GetComponent<BattleButtonMotion>() == null;
        private float RestScale => _selected && CanRespond ? 1.015f : 1f;
        private float Duration => _theme != null ? _theme.MotionDuration : 0.14f;
        private float PressScale => _theme != null ? _theme.PressScale : 0.97f;

        private void Clicked()
        {
            // Native Button checks interactable before invoking its event. An earlier command
            // listener may disable the control, so do not suppress that accepted click's audio.
            if (!isActiveAndEnabled || _button == null || !_button.IsActive()) return;
            (_audio != null ? _audio : AevarethUiRuntime.Audio)?.Play(_cue);
            StopMotion();
            if (!OwnsScale || AevarethUiPreferences.ReducedMotion)
            {
                RestoreScale();
                return;
            }
            if (!Application.isPlaying || Duration <= 0f)
            {
                transform.localScale = _originalScale * RestScale;
                return;
            }
            _motion = StartCoroutine(ClickPulse());
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || !CanRespond) return;
            _pressed = true;
            RefreshScale();
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            _pressed = false;
            RefreshScale();
        }

        public void OnPointerExit(PointerEventData data)
        {
            _pressed = false;
            RefreshScale();
        }

        public void OnSelect(BaseEventData data)
        {
            _selected = true;
            RefreshScale();
        }

        public void OnDeselect(BaseEventData data)
        {
            _selected = _pressed = false;
            RefreshScale();
        }

        private void RefreshScale()
        {
            CacheButton();
            StopMotion();
            if (!OwnsScale) return;
            if (!CanRespond || AevarethUiPreferences.ReducedMotion)
            {
                RestoreScale();
                return;
            }
            Vector3 target = _originalScale * (_pressed ? PressScale : RestScale);
            if (!Application.isPlaying || Duration <= 0f)
            {
                transform.localScale = target;
                return;
            }
            _motion = StartCoroutine(MoveTo(target));
        }

        private IEnumerator ClickPulse()
        {
            yield return TweenScale(_originalScale * PressScale, Duration * 0.4f);
            yield return TweenScale(_originalScale * RestScale, Duration * 0.6f);
            _motion = null;
        }

        private IEnumerator MoveTo(Vector3 target)
        {
            yield return TweenScale(target, Duration);
            _motion = null;
        }

        private IEnumerator TweenScale(Vector3 target, float duration)
        {
            Vector3 from = transform.localScale;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (!OwnsScale) yield break;
                if (!CanRespond || AevarethUiPreferences.ReducedMotion)
                {
                    RestoreScale();
                    yield break;
                }
                elapsed += Time.unscaledDeltaTime;
                transform.localScale = Vector3.LerpUnclamped(from, target,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
                yield return null;
            }
            if (OwnsScale) transform.localScale = target;
        }

        private void StopMotion()
        {
            if (_motion != null) StopCoroutine(_motion);
            _motion = null;
        }

        private void RestoreScale()
        {
            if (OwnsScale) transform.localScale = _originalScale;
        }
    }
}
