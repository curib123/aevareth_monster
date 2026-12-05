using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Fits the active effect groups into one compact row beside a health panel.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleStatusIndicatorRow : MonoBehaviour
    {
        [SerializeField] private SkillBuffHitIndicators _buff, _debuff, _shield;
        [SerializeField, Min(1f)] private float _markSize = 58f;
        [SerializeField, Min(0f)] private float _markGap = 5f;
        [SerializeField, Min(0f)] private float _groupGap = 14f;

        private SkillBuffHitIndicators[] _groups;

        public SkillBuffHitIndicators Buff => _buff;
        public SkillBuffHitIndicators Debuff => _debuff;
        public SkillBuffHitIndicators Shield => _shield;

        internal void Sample(float time, bool reducedMotion, bool reducedFlash)
        {
            _groups ??= new[] { _buff, _debuff, _shield };
            int marks = 0;
            int groups = 0;
            foreach (var group in _groups)
            {
                if (group == null || group.VisibleCount == 0) continue;
                marks += group.VisibleCount;
                groups++;
            }
            if (marks == 0) return;

            Rect bounds = ((RectTransform)transform).rect;
            float naturalWidth = marks * _markSize + (marks - groups) * _markGap + (groups - 1) * _groupGap;
            float scale = Mathf.Clamp01(Mathf.Min(bounds.width / naturalWidth, bounds.height / _markSize));
            if (scale <= 0f) return;
            float cursor = -naturalWidth * scale * .5f;
            foreach (var group in _groups)
            {
                if (group == null || group.VisibleCount == 0) continue;
                float width = (group.VisibleCount * (_markSize + _markGap) - _markGap) * scale;
                group.SetLayout(cursor + width * .5f, _markSize * scale, _markGap * scale);
                group.Sample(time, reducedMotion, reducedFlash);
                cursor += width + _groupGap * scale;
            }
        }
    }
}
