using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public enum ProgressionFighterState { Waiting, Active, Done }

    /// <summary>
    /// One authored fighter chip on the Victory card: the companion's portrait, its own share of the battle EXP,
    /// its level and a small progress bar. The chip only presents values it is given; it never awards anything.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ProgressionFighterChip : MonoBehaviour
    {
        [SerializeField] private Image _portrait;
        [SerializeField] private Text _experience, _level;
        [SerializeField] private RectTransform _fill;
        [SerializeField] private Graphic _highlight;
        [SerializeField] private CanvasGroup _group;
        [Header("State styling")]
        [SerializeField, Range(0f, 1f)] private float _waitingAlpha = .5f;
        [SerializeField, Range(0f, 1f)] private float _doneAlpha = .82f;
        [SerializeField, Range(.5f, 1f)] private float _restingScale = .9f;
        private Sprite _shownSprite;
        private float _shownFill = -1f;

        public Image Portrait => _portrait;
        public Text Experience => _experience;
        public Text Level => _level;
        public ProgressionFighterState State { get; private set; }

        /// <param name="emphasis">0..1 ease of the active chip's arrival; resting chips use 1.</param>
        public void Present(Sprite portrait, int earnedExperience, int level, float fill, ProgressionFighterState state, float emphasis)
        {
            State = state;
            if (_portrait != null && _shownSprite != portrait)
            {
                _shownSprite = portrait;
                _portrait.sprite = portrait;
                _portrait.enabled = portrait != null;
                _portrait.preserveAspect = true;
            }
            SetText(_experience, "+" + Mathf.Max(0, earnedExperience) + " EXP");
            SetText(_level, "Lv. " + level);
            fill = Mathf.Clamp01(fill);
            if (_fill != null && !Mathf.Approximately(_shownFill, fill))
            {
                _shownFill = fill;
                _fill.anchorMax = new Vector2(fill, _fill.anchorMax.y);
            }
            bool active = state == ProgressionFighterState.Active;
            float arrive = active ? Mathf.Clamp01(emphasis) : 1f;
            if (_highlight != null && _highlight.gameObject.activeSelf != active) _highlight.gameObject.SetActive(active);
            if (_highlight != null && active) _highlight.canvasRenderer.SetAlpha(arrive);
            if (_group != null)
                _group.alpha = active ? Mathf.Lerp(_waitingAlpha, 1f, arrive) :
                    state == ProgressionFighterState.Done ? _doneAlpha : _waitingAlpha;
            float scale = active && !AevarethUiPreferences.ReducedMotion
                ? Mathf.Lerp(_restingScale, 1f, arrive) : active ? 1f : _restingScale;
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        public void Clear()
        {
            _shownSprite = null;
            _shownFill = -1f;
            transform.localScale = Vector3.one;
        }

        private static void SetText(Text text, string value) { if (text != null && text.text != value) text.text = value; }
    }
}
