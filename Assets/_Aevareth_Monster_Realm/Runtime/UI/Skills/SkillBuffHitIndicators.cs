using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Repeats authored Buff artwork for the hit budget published by the battle.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillBuffHitIndicators : MonoBehaviour
    {
        [SerializeField] private Image _unit;
        [SerializeField] private Sprite[] _frames = Array.Empty<Sprite>();
        [SerializeField] private Color _accent = Color.white;
        [SerializeField, Range(0, 12)] private float _framesPerSecond = 4;
        [SerializeField, Range(0, 8)] private float _bob = 3;
        [SerializeField, Range(8, 24)] private float _headGap = 12;
        [SerializeField, Range(40, 100)] private float _maxSize = 74;
        [SerializeField, Range(.12f, .4f)] private float _transition = .24f;

        private sealed class Cell
        {
            public Image Mark, FirstMote, SecondMote;
            public float Seat, PreviousSeat, ArrivedAt;
            public float LeavingAt = float.NegativeInfinity;
            public float LeavingSize, LeavingOpacity;
            public Sprite LeavingSprite;
        }

        private readonly List<Cell> _cells = new List<Cell>(5);
        private int _visibleCount, _peakCount;
        private float _changedAt;
        private Rect _body;
        private float _left, _right, _top;

        public int VisibleCount => _visibleCount;
        public Sprite UnitSprite => _frames.Length > 0 ? _frames[0] : null;
        public bool IsDissolving => _visibleCount == 0 && _peakCount > 0 && Time.unscaledTime - _changedAt < _transition;
        internal Image GetUnit(int index) => index >= 0 && index < _visibleCount ? _cells[index].Mark : null;

        public void Configure(Image unit, Sprite[] frames, Color accent, float framesPerSecond, float bob)
        {
            _unit = unit;
            _frames = frames;
            _accent = accent;
            _framesPerSecond = framesPerSecond;
            _bob = Mathf.Clamp(bob, 1f, 5f);
        }

        public void Fit(Rect body, float left, float right, float top)
        {
            _body = body;
            _left = left;
            _right = right;
            _top = top;
        }

        public void SetCount(int remaining)
        {
            remaining = Mathf.Max(0, remaining);
            if (remaining == _visibleCount || _unit == null || UnitSprite == null) return;
            float now = Time.unscaledTime;
            while (_cells.Count < remaining)
                _cells.Add(new Cell { Mark = Clone(), FirstMote = Clone(), SecondMote = Clone() });

            for (int index = 0; index < Mathf.Max(remaining, _visibleCount); index++)
            {
                var cell = _cells[index];
                if (index >= _visibleCount)
                {
                    cell.Seat = index - (remaining - 1) * .5f;
                    cell.ArrivedAt = now;
                    cell.LeavingAt = float.NegativeInfinity;
                }
                else if (index >= remaining)
                {
                    cell.LeavingAt = now;
                    cell.LeavingSprite = cell.Mark.sprite != null ? cell.Mark.sprite : UnitSprite;
                    cell.LeavingSize = cell.Mark.rectTransform.sizeDelta.x;
                    cell.LeavingOpacity = cell.Mark.color.a;
                }
                cell.PreviousSeat = cell.Seat;
            }
            _peakCount = Mathf.Max(remaining, _peakCount);
            _visibleCount = remaining;
            _changedAt = now;
        }

        /// <summary>Returns true while expired units still have a visible dissolve.</summary>
        public bool Sample(float time, bool reducedMotion, bool reducedFlash, float fade)
        {
            if (_peakCount == 0) return false;
            float center = _body.center.x;
            float width = Mathf.Max(0, 2f * Mathf.Min(center - _left, _right - center));
            float headGap = Mathf.Min(_headGap, Mathf.Max(0f, (_top - _body.yMax) * .15f));
            float baseY = _body.yMax + headGap;
            float widthFit = width / Mathf.Max(1f, _peakCount * 1.13f - .13f);
            float heightFit = Mathf.Max(0, _top - baseY - 9f);
            float size = Mathf.Min(Mathf.Clamp(_body.height * .27f, 52f, _maxSize), Mathf.Min(widthFit, heightFit));
            float spacing = size * 1.13f;
            float recenter = reducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, (time - _changedAt) / _transition);
            float opacity = fade * (reducedFlash ? .76f : 1f);
            bool dissolving = false;

            for (int index = 0; index < _cells.Count; index++)
            {
                var cell = _cells[index];
                if (index < _visibleCount)
                {
                    cell.Seat = Mathf.Lerp(cell.PreviousSeat, index - (_visibleCount - 1) * .5f, recenter);
                    float age = Mathf.Max(0f, time - cell.ArrivedAt);
                    float entering = Mathf.SmoothStep(0f, 1f, age / _transition);
                    float wave = reducedMotion ? 0f : Mathf.Sin(time * 2.3f + index * .31f);
                    int frame = reducedMotion ? 0 : Mathf.FloorToInt(Mathf.Max(0f, age - .06f) * _framesPerSecond) % _frames.Length;
                    Vector2 point = new Vector2(center + cell.Seat * spacing, baseY + size * .5f + wave * _bob);
                    Draw(cell.Mark, _frames[frame], point, size * Mathf.Lerp(.91f, 1f, entering) * (1f + .026f * wave),
                        Color.white, opacity * Mathf.Lerp(.76f, 1f, entering));
                    HideMotes(cell);
                    continue;
                }

                float exit = Mathf.Max(0f, time - cell.LeavingAt) / _transition;
                if (exit >= 1f)
                {
                    cell.Mark.enabled = false;
                    HideMotes(cell);
                    continue;
                }
                dissolving = true;
                float drift = reducedMotion ? 0f : exit;
                Vector2 origin = new Vector2(center + cell.Seat * spacing, baseY + size * .5f);
                float dissolve = Mathf.SmoothStep(0f, 1f, exit);
                Draw(cell.Mark, cell.LeavingSprite, origin + Vector2.up * (size * .16f * drift),
                    Mathf.Lerp(cell.LeavingSize, size * .14f, drift), Color.Lerp(Color.white, _accent, dissolve),
                    Mathf.Min(opacity, cell.LeavingOpacity) * (1f - dissolve));
                if (reducedMotion) { HideMotes(cell); continue; }
                float glint = opacity * .58f * Mathf.Sin(exit * Mathf.PI);
                Draw(cell.FirstMote, cell.LeavingSprite, origin + size * (Vector2.left * .34f + Vector2.up * .38f) * drift,
                    size * .21f, _accent, glint);
                Draw(cell.SecondMote, cell.LeavingSprite, origin + size * (Vector2.right * .28f + Vector2.up * .49f) * drift,
                    size * .15f, _accent, glint * .8f);
            }
            return dissolving;
        }

        public void Clear()
        {
            _visibleCount = _peakCount = 0;
            foreach (var cell in _cells)
            {
                cell.Mark.enabled = false;
                cell.LeavingAt = float.NegativeInfinity;
                HideMotes(cell);
            }
        }

        private Image Clone()
        {
            var image = Instantiate(_unit, transform, false);
            image.enabled = false;
            image.gameObject.SetActive(true);
            return image;
        }

        private static void Draw(Image image, Sprite sprite, Vector2 point, float size, Color tint, float alpha)
        {
            image.enabled = size > .5f && alpha > .01f;
            if (!image.enabled) return;
            if (image.sprite != sprite) image.sprite = sprite;
            image.rectTransform.anchoredPosition = point;
            image.rectTransform.sizeDelta = Vector2.one * size;
            tint.a = Mathf.Clamp01(alpha);
            image.color = tint;
        }

        private static void HideMotes(Cell cell)
        {
            cell.FirstMote.enabled = cell.SecondMote.enabled = false;
        }

        private void OnDisable() => Clear();
    }
}
