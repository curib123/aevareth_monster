using System.Collections;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Animates an authored elemental prism and existing fighter; never issues gameplay commands.</summary>
    public sealed class BattlePrismDeployment : MonoBehaviour
    {
        [SerializeField] private Image _monster;
        [SerializeField] private CanvasGroup _shadow;
        [SerializeField] private RectTransform _prism;
        [SerializeField] private Image _closed, _upper, _lower, _glow;
        [SerializeField] private BattleRingGraphic _ring;
        [Tooltip("Elemental energy released as the Prism opens and drawn back in as the monster materialises.")]
        [SerializeField] private PrismMotes _motes;
        [SerializeField] private bool _fromRight;
        [SerializeField, Min(.05f)] private float _throwSeconds = .45f, _openSeconds = .18f, _revealSeconds = .42f;
        [SerializeField, Min(0f)] private float _arcHeight = 200f;
        [SerializeField, Min(16f)] private float _prismSize = 140f;
        [Header("Audio events (NonSkillSfxCatalog ids), fired at the phase boundaries")]
        [SerializeField] private string _throwCue = PrismCues.Throw, _openCue = PrismCues.Open,
            _materializeCue = PrismCues.SummonMaterialize, _completeCue = PrismCues.SummonComplete;
        private Color _monsterColor;
        private Vector3 _monsterScale;
        private Vector2 _monsterPosition, _target, _start;
        private float _shadowAlpha;
        private bool _prepared, _reducedMotion, _reducedFlash;
        private Color _elementColor;
        private MapElement _element;
        public bool IsPlaying { get; private set; }
        public float Duration => _throwSeconds + _openSeconds + _revealSeconds;

        public void HideMonster()
        {
            if (_prepared || _monster == null) return;
            _monsterColor = _monster.color;
            _monsterScale = _monster.rectTransform.localScale;
            _monsterPosition = _monster.rectTransform.anchoredPosition;
            _shadowAlpha = _shadow != null ? _shadow.alpha : 1f;
            _prepared = true;
            SetMonster(0f);
        }

        public IEnumerator Play(MapElement element, bool reducedMotion, bool reducedFlash)
        {
            Begin(element, reducedMotion, reducedFlash);
            IsPlaying = true;
            float elapsed = 0f, duration = reducedMotion ? .18f : Duration;
            bool threw = false, opened = false, materializing = false;
            try
            {
                while (elapsed < duration)
                {
                    float time = elapsed / duration * Duration;
                    if (!reducedMotion && !threw) { AevarethUiRuntime.PlayCue(_throwCue); threw = true; }
                    if (!reducedMotion && !opened && time >= _throwSeconds)
                    { AevarethUiRuntime.PlayCue(_openCue); AevarethUiRuntime.PlayCue(PrismCues.Element(_element)); opened = true; }
                    if (!materializing && (reducedMotion || time >= _throwSeconds + _openSeconds))
                    { AevarethUiRuntime.PlayCue(_materializeCue); materializing = true; }
                    Sample(elapsed / duration);
                    EmitMotes(time, Time.unscaledDeltaTime, reducedMotion, reducedFlash);
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
                Sample(1f);
                AevarethUiRuntime.PlayCue(_completeCue);
            }
            finally { Cancel(); }
        }

        private float _moteCarry;
        private bool _openedBurst;
        private void EmitMotes(float time, float deltaTime, bool reducedMotion, bool reducedFlash)
        {
            if (_motes == null || reducedMotion || _prism == null) return;
            float density = reducedFlash ? .5f : 1f;
            Vector3 center = _prism.position;
            if (time < _throwSeconds) return;
            if (!_openedBurst) { _openedBurst = true; _motes.Burst(center, Mathf.CeilToInt(14 * density), 90f, .5f, _elementColor); }
            if (time >= _throwSeconds + _openSeconds)
            {
                // The monster takes shape as the released energy gathers into it.
                _moteCarry += 55f * density * deltaTime;
                int count = Mathf.FloorToInt(_moteCarry); _moteCarry -= count;
                if (count > 0) _motes.Converge(center, count, _prismSize * .9f, .4f, _elementColor);
            }
        }

        /// <summary>Deterministic camera-preview and animation sampling without creating any UI.</summary>
        public void Preview(MapElement element, float progress, bool reducedMotion = false, bool reducedFlash = false)
        {
            Begin(element, reducedMotion, reducedFlash);
            Sample(progress);
        }

        private void Begin(MapElement element, bool reducedMotion, bool reducedFlash)
        {
            HideMonster();
            if (_monster == null || _prism == null) return;
            _reducedMotion = reducedMotion; _reducedFlash = reducedFlash;
            _element = element;
            _elementColor = MapElementGraphic.ElementColor(element);
            Sprite icon = CommerceCatalog.Load()?.PrismFor(element)?.Icon;
            foreach (Image image in new[] { _closed, _upper, _lower })
                if (image != null) { image.sprite = icon; image.enabled = icon != null; }
            gameObject.SetActive(true);
            var root = (RectTransform)transform;
            root.ForceUpdateRectTransforms();
            var arena = (RectTransform)_monster.transform.parent;
            _target = root.InverseTransformPoint(arena.TransformPoint(arena.rect.min + _monsterPosition));
            _start = new Vector2(_fromRight ? root.rect.xMax + _prismSize : root.rect.xMin - _prismSize, _target.y + 220f);
            _prism.sizeDelta = Vector2.one * _prismSize;
        }

        private void Sample(float progress)
        {
            if (!_prepared || _prism == null) return;
            float time = Mathf.Clamp01(progress) * Duration;
            float flight = Mathf.Clamp01(time / Mathf.Max(.05f, _throwSeconds));
            float opening = Mathf.Clamp01((time - _throwSeconds) / Mathf.Max(.05f, _openSeconds));
            float reveal = Mathf.Clamp01((time - _throwSeconds - _openSeconds) / Mathf.Max(.05f, _revealSeconds));
            if (_reducedMotion) { flight = opening = 1f; reveal = Mathf.Clamp01(progress); }
            _prism.anchoredPosition = Vector2.Lerp(_start, _target, flight) +
                Vector2.up * (_reducedMotion ? 0f : Mathf.Sin(flight * Mathf.PI) * _arcHeight);
            _prism.localRotation = Quaternion.Euler(0, 0, _reducedMotion ? 0f : (1f - flight) * (_fromRight ? -720f : 720f));
            if (_closed != null) _closed.gameObject.SetActive(opening <= 0f);
            float fade = 1f - reveal;
            Half(_upper, opening, fade, true);
            Half(_lower, opening, fade, false);
            if (_glow != null)
            {
                _glow.rectTransform.anchoredPosition = _target + Vector2.up * _prismSize * .35f;
                _glow.rectTransform.sizeDelta = Vector2.one * _prismSize * Mathf.Lerp(1f, 3f, reveal);
                _glow.color = new Color(_elementColor.r, _elementColor.g, _elementColor.b,
                    _reducedFlash || _reducedMotion ? 0f : Mathf.Sin(opening * Mathf.PI * .5f) * fade * .32f);
            }
            if (_ring != null)
            {
                _ring.rectTransform.anchoredPosition = _target;
                _ring.rectTransform.sizeDelta = new Vector2(2f, .55f) * _prismSize * Mathf.Lerp(.2f, 1.8f, reveal);
                _ring.color = new Color(_elementColor.r, _elementColor.g, _elementColor.b,
                    _reducedFlash || _reducedMotion ? 0f : opening * fade * .65f);
            }
            SetMonster(Mathf.SmoothStep(0f, 1f, reveal));
        }

        private void Half(Image half, float opening, float alpha, bool upper)
        {
            if (half == null) return;
            half.gameObject.SetActive(opening > 0f && !_reducedMotion);
            half.rectTransform.anchoredPosition = Vector2.up * opening * _prismSize * (upper ? .55f : -.12f);
            half.rectTransform.localRotation = Quaternion.Euler(0, 0, opening * (upper ? -30f : 12f));
            half.color = new Color(1f, 1f, 1f, alpha);
        }

        private void SetMonster(float reveal)
        {
            if (_monster == null) return;
            Color tint = _monsterColor; tint.a *= reveal; _monster.color = tint;
            _monster.rectTransform.localScale = _monsterScale * (_reducedMotion ? 1f : Mathf.Lerp(.04f, 1f, reveal));
            _monster.rectTransform.anchoredPosition = _monsterPosition + Vector2.up * (_reducedMotion ? 0f : (1f - reveal) * 24f);
            if (_shadow != null) _shadow.alpha = _shadowAlpha * reveal;
            _monster.GetComponent<BattleMonsterVisual>()?.Synchronize();
        }

        public void Cancel()
        {
            if (_prepared && _monster != null)
            {
                _monster.color = _monsterColor;
                _monster.rectTransform.localScale = _monsterScale;
                _monster.rectTransform.anchoredPosition = _monsterPosition;
                _monster.GetComponent<BattleMonsterVisual>()?.Synchronize();
            }
            if (_prepared && _shadow != null) _shadow.alpha = _shadowAlpha;
            _motes?.Clear(); _openedBurst = false; _moteCarry = 0f;
            _prepared = false; IsPlaying = false;
            gameObject.SetActive(false);
        }
    }
}
