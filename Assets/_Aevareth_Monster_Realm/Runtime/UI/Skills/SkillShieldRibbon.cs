using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Draws the orbiting shield copies assigned to one side of the monster.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillShieldRibbon : MaskableGraphic
    {
        public const int ShieldCount = 3;
        private const float Turn = 2f * Mathf.PI;

        [Tooltip("Draw shields on the far side of the monster.")]
        public bool Rear;
        [Tooltip("The complete transparent artwork used for every shield.")]
        public Texture2D Current;
        [SerializeField, Range(.15f, .9f)] private float _revolutionsPerSecond = .35f;
        [SerializeField, Range(.45f, 1.1f)] private float _shieldDiameter = .94f;

        public override Texture mainTexture => Current != null ? Current : base.mainTexture;

        private Vector2 _center, _radius;
        private float _flow, _envelope, _recoil, _exit;
        private bool _softFlash;

        public void SetSample(Vector2 center, Vector2 radius, float flow, float envelope, float recoil, float exit, bool reducedFlash)
        {
            if (Current == null || envelope <= .001f || radius.x < 1f || radius.y < 1f) { Hide(); return; }
            if (enabled && _center == center && _radius == radius && _flow == flow && _envelope == envelope &&
                _recoil == recoil && _exit == exit && _softFlash == reducedFlash) return;
            _center = center; _radius = radius;
            _flow = flow; _envelope = envelope; _recoil = recoil; _exit = exit; _softFlash = reducedFlash;
            enabled = true;
            SetVerticesDirty();
        }

        public void Hide()
        {
            _envelope = 0f;
            if (enabled) enabled = false;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_envelope <= .001f) return;

            float phase = Mathf.Repeat(_flow * _revolutionsPerSecond, 1f) * Turn + .44f;
            float opacity = _envelope * (_softFlash ? .68f : 1f);
            for (int i = 0; i < ShieldCount; i++)
            {
                float angle = phase + i * Turn / ShieldCount;
                float depth = Mathf.Sin(angle), side = Mathf.Cos(angle);
                if (Rear != (depth < 0f)) continue;

                // The narrow profile at either side conceals the sort-order handoff.
                float oblique = Mathf.SmoothStep(0f, 1f, Mathf.Abs(depth));
                float height = -depth * (1f - .15f * depth) + .12f * side;
                var center = _center + new Vector2(_radius.x * side, _radius.y * height);
                float scale = (.89f + .15f * depth + .12f * _recoil) * (1f - .30f * _exit);
                float halfSize = _radius.x * _shieldDiameter * .5f * scale;
                float aspect = Mathf.Lerp(.58f, 1f, oblique);
                var right = new Vector2(aspect * side, -depth) * halfSize;
                var up = new Vector2(aspect * depth, side) * halfSize;
                var tint = color;
                tint.a *= opacity * (.92f + .07f * depth) * Mathf.Lerp(.84f, 1f, oblique);

                int start = mesh.currentVertCount;
                mesh.AddVert(center - right - up, tint, Vector2.zero);
                mesh.AddVert(center - right + up, tint, Vector2.up);
                mesh.AddVert(center + right + up, tint, Vector2.one);
                mesh.AddVert(center + right - up, tint, Vector2.right);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
