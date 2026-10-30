using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Editable reference-space placements shared by the approved portrait screens.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class GildedLayout : MonoBehaviour
    {
        [SerializeField] private RectTransform _root;
        [SerializeField] private Canvas _canvas;
        [SerializeField] private bool _fitSafeArea = true;
        [SerializeField] private RectTransform[] _targets = Array.Empty<RectTransform>();
        [SerializeField] private Rect[] _placements = Array.Empty<Rect>();
        private Vector2 _lastSize, _lastDisplay, _lastCanvasSize;
        private Rect _lastSafe;
        private void OnEnable() {Canvas.willRenderCanvases+=CheckLayout;ApplyLayout();}
        private void OnDisable()=>Canvas.willRenderCanvases-=CheckLayout;
        private void LateUpdate()
        {CheckLayout();}
        private void CheckLayout()
        {
            if (_root == null) return;
            PortraitResponsiveLayout.GetDisplayBounds(_canvas, out var display, out var safe);
            Vector2 canvasSize=_canvas!=null?((RectTransform)_canvas.transform).rect.size:Vector2.zero;
            if (_root.rect.size != _lastSize || canvasSize!=_lastCanvasSize || display != _lastDisplay || safe != _lastSafe) ApplyLayout();
        }
        public void ApplyLayout()
        {
            if (_root == null) return;
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
            PortraitResponsiveLayout.GetDisplayBounds(_canvas, out var display, out var safe);
            if (_fitSafeArea && _canvas != null)
                PortraitResponsiveLayout.ApplyRoot(_root, PortraitResponsiveLayout.Calculate(((RectTransform)_canvas.transform).rect.size, display, safe));
            Vector2 size = _root.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            for (int i = 0; i < Math.Min(_targets.Length, _placements.Length); i++) Place(_targets[i], _placements[i], size);
            _lastSize = size; _lastDisplay = display; _lastSafe = safe;_lastCanvasSize=_canvas!=null?((RectTransform)_canvas.transform).rect.size:Vector2.zero;
        }
        public void SetReferencePlacement(RectTransform target, Rect reference)
        {
            if (target == null || _root == null) return;
            for (int i = 0; i < Math.Min(_targets.Length, _placements.Length); i++)
            {
                if (_targets[i] != target) continue;
                _placements[i] = reference;
                Place(target, reference, _root.rect.size);
                return;
            }
        }
        public static void Place(RectTransform target, Rect reference, Vector2 size)
        {
            if (target == null) return;
            float sx = size.x / 941f, sy = size.y / 1672f;
            PortraitResponsiveLayout.Place(target, (reference.x + reference.width * .5f) * sx,
                (1672f - reference.y - reference.height * .5f) * sy, reference.width * sx, reference.height * sy);
        }
    }
}
