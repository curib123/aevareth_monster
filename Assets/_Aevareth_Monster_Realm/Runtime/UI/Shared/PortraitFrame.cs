using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fills the portrait safe area with a responsive, uniformly scaled coordinate space.</summary>
    [ExecuteAlways, RequireComponent(typeof(Canvas))]
    public sealed class PortraitFrame : MonoBehaviour
    {
        [SerializeField] private RectTransform _background;
        [SerializeField] private RectTransform _content;
        private Vector2 _lastCanvas;
        private Rect _lastSafe;
        private Sprite _lastSprite;
        private Vector2 _lastDisplay;
        private Canvas _canvas;
        public RectTransform Content => _content;
        public RectTransform Background => _background;

        internal void UseBackground(RectTransform background)
        {
            _background = background;
            ApplyLayout();
        }

        private void OnEnable() => ApplyLayout();

        private void LateUpdate()
        {
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            var rect = (RectTransform)transform;
            PortraitResponsiveLayout.GetDisplayBounds(_canvas, out Vector2 display, out Rect safe);
            var image = _background != null ? _background.GetComponent<Image>() : null;
            if (rect.rect.size != _lastCanvas || safe != _lastSafe || display != _lastDisplay ||
                (image != null && image.sprite != _lastSprite)) ApplyLayout();
        }

        public void ApplyLayout()
        {
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            var rect = (RectTransform)transform;
            Vector2 size = rect.rect.size;
            PortraitResponsiveLayout.GetDisplayBounds(_canvas, out Vector2 display, out Rect safe);
            if (size.x <= 0 || size.y <= 0 || display.x <= 0 || display.y <= 0) return;
            PortraitResponsiveLayout.ApplyRoot(_content, PortraitResponsiveLayout.Calculate(size, display, safe));
            var image = _background != null ? _background.GetComponent<Image>() : null;
            if (image != null && image.TryGetComponent<BattleBackdropMesh>(out _))
            {
                if (!TryGetComponent<BattleStageLayout>(out var stage) || !stage.UsesBattleDeck)
                    PortraitResponsiveLayout.Stretch(_background);
            }
            else if (_background != null)
            {
                float aspect = image != null && image.sprite != null
                    ? image.sprite.rect.width / image.sprite.rect.height : 9f / 16f;
                float width = Mathf.Max(size.x, size.y * aspect);
                _background.anchorMin = _background.anchorMax = new Vector2(0.5f, 0.5f);
                _background.pivot = new Vector2(0.5f, 0.5f);
                _background.anchoredPosition = Vector2.zero;
                _background.sizeDelta = new Vector2(width, width / aspect);
            }
            _lastCanvas = size;
            _lastSafe = safe;
            _lastDisplay = display;
            _lastSprite = image != null ? image.sprite : null;
            if (TryGetComponent<WorldMapLayout>(out var map)) map.ApplyLayout();
            // Runtime battle resizing waits for an idle pose in BattleScreen.Update.
            if (!Application.isPlaying && TryGetComponent<BattleStageLayout>(out var battle)) battle.ApplyResponsiveLayout();
        }
    }
}
