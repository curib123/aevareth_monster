using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Prefab-owned quiet status design. Counters observe combat, never run their own duration clock.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillStatusPresentation : MaskableGraphic
    {
        [SerializeField] private string _sourceSkillId;
        [SerializeField] private StatusKind _status;
        [SerializeField] private bool _shield;
        [SerializeField] private Color _accent = new Color(.62f, .86f, .72f);
        [SerializeField] private Text _counter;
        private int _turns, _shieldHp;
        private bool _hitBased;
        private Vector2 _badge;
        private float _radius = 115f, _phase;
        private float _lastHitTime = float.NegativeInfinity;
        private bool _quiet;

        public string SourceSkillId => _sourceSkillId;
        public int RemainingTurns => _hitBased ? 0 : _turns;
        public int RemainingHits => _hitBased ? _turns : 0;
        public int ShieldHp => _shieldHp;
        public string CounterText => _counter != null ? _counter.text : string.Empty;
        public StatusKind Status => _status;
        public bool IsShield => _shield;

        public static bool Supports(BattleSkill skill) => skill != null &&
            (skill.Kind == SkillKind.Shield || ((skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Debuff) && skill.Status != StatusKind.None));

        public const string FallbackResource = "Aevareth/UI/SkillStatusFallback";
        public static SkillStatusPresentation Create(Transform parent, BattleSkill source, Color accent)
        {
            if(Application.isPlaying)
            {
                var prefab=Resources.Load<SkillStatusPresentation>(FallbackResource);
                if(prefab==null)return null;
                var instance=Instantiate(prefab,parent,false);
                instance.ConfigureDesign(source,accent,instance._counter);return instance;
            }
#if UNITY_EDITOR
            var root = new GameObject("Persistent Skill Status", typeof(RectTransform), typeof(CanvasRenderer), typeof(SkillStatusPresentation));
            root.layer = parent.gameObject.layer; root.transform.SetParent(parent, false);
            var view = root.GetComponent<SkillStatusPresentation>();
            view.rectTransform.sizeDelta = new Vector2(400, 300);
            var label = new GameObject("Remaining Status", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            label.layer = root.layer; label.transform.SetParent(root.transform, false);
            var text = label.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 18; text.fontStyle = FontStyle.Bold; text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(.97f, .92f, .76f); text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow; text.verticalOverflow = VerticalWrapMode.Overflow;
            text.rectTransform.sizeDelta = new Vector2(96, 28);
            view.ConfigureDesign(source, accent, text); root.SetActive(false);
            return view;
#else
            return null;
#endif
        }

        /// <summary>Author this on an inactive child of each supporting skill prefab; cast instances keep it dormant.</summary>
        public void ConfigureDesign(BattleSkill skill, Color accent, Text counter)
        {
            _sourceSkillId = skill != null ? skill.Id : string.Empty;
            _shield = skill != null && skill.Kind == SkillKind.Shield;
            _status = skill != null ? skill.Status : StatusKind.None;
            _accent = accent; _counter = counter; raycastTarget = false;
            ClearStatus();
        }

        public void CopyDesign(SkillStatusPresentation template, BattleSkill source, StatusKind status, bool shield)
        {
            _sourceSkillId = source != null ? source.Id : string.Empty;
            _status = status; _shield = shield;
            _accent = template != null ? template._accent : shield ? new Color(.42f, .81f, .94f) :
                status == StatusKind.Poison ? new Color(.69f, .84f, .32f) :
                status >= StatusKind.Weaken ? new Color(.85f, .51f, .7f) : new Color(.83f, .77f, .45f);
            raycastTarget = false;
        }

        public void SetStatus(int turns, int shieldHp, int badgeIndex, int badgeCount, float radius, bool hitBased = false)
        {
            _turns = Mathf.Max(0, turns); _shieldHp = _shield ? Mathf.Max(0, shieldHp) : 0;
            _hitBased = hitBased;
            _radius = Mathf.Clamp(radius, 80f, 180f);
            int row = badgeIndex / 4;
            int rowCount = Mathf.Min(4, badgeCount - row * 4);
            _badge = new Vector2((badgeIndex % 4 - (rowCount - 1) * .5f) * 98f, -42f - row * 38f);
            if (_counter != null)
            {
                _counter.rectTransform.anchoredPosition = _badge;
                string remaining = _turns + (_hitBased ? "h" : "t");
                _counter.text = _shield ? _shieldHp + " HP / " + remaining : Name(_status) + " " + remaining;
            }
            gameObject.SetActive(_turns > 0 && (!_shield || _shieldHp > 0));
            SetVerticesDirty();
        }

        /// <summary>Animate an already visible hit-limited marker without reading a future combat snapshot.</summary>
        public void ReactToHit()
        {
            if (_hitBased && _turns > 0 && gameObject.activeSelf) _lastHitTime = Time.unscaledTime;
        }

        public void Sample(float time, bool reducedMotion, bool reducedFlash)
        {
            // Only a slow two-pixel drift; no opacity pulses, strobes, lights, actor tints or global flash.
            float hitAge = Time.unscaledTime - _lastHitTime;
            float reaction = hitAge >= 0f && hitAge < .25f ? (1f - hitAge / .25f) * 4f : 0f;
            float phase = reducedMotion || reducedFlash ? 0 : Mathf.Sin(time * 1.15f) * 2f + reaction;
            bool quiet = reducedFlash;
            if (Mathf.Abs(phase - _phase) < .15f && quiet == _quiet) return;
            _phase = phase; _quiet = quiet; SetVerticesDirty();
        }

        public void ClearStatus()
        {
            _turns = _shieldHp = 0; _phase = 0; _hitBased = false; _lastHitTime = float.NegativeInfinity;
            if (_counter != null) _counter.text = string.Empty;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); if (_turns <= 0 || (_shield && _shieldHp <= 0)) return;
            Color faint = _accent; faint.a = _quiet ? .25f : .36f;
            Color ink = new Color(.025f, .065f, .065f, .86f);
            Quad(mesh, _badge + new Vector2(-48, -15), _badge + new Vector2(48, 15), ink);
            Stroke(mesh, _badge + new Vector2(-45, -14), _badge + new Vector2(45, -14), 1.3f, _accent);
            float r = _radius + _phase;
            if (_shield || _status == StatusKind.Guard)
            {
                // A hollow faceted aegis leaves the monster silhouette readable.
                Vector2 previous = new Vector2(-r, 10);
                for (int i = 1; i <= 6; i++)
                {
                    float angle = Mathf.PI - i * Mathf.PI / 6;
                    Vector2 next = new Vector2(Mathf.Cos(angle) * r, 10 + Mathf.Sin(angle) * 110f);
                    Stroke(mesh, previous, next, _shield ? 3f : 1.8f, faint); previous = next;
                }
                if (_shield) Stroke(mesh, new Vector2(-r, 10), new Vector2(r, 10), 1.3f, faint);
            }
            else if (_status == StatusKind.Empower)
            {
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < 3; i++)
                    {
                        var top = new Vector2(side * (r - 12), 28 + i * 23 + _phase);
                        Stroke(mesh, top + new Vector2(-9, -10), top, 2.8f, faint);
                        Stroke(mesh, top, top + new Vector2(9, -10), 2.8f, faint);
                    }
            }
            else if (_status == StatusKind.Focus)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    var center = new Vector2(side * (r - 7), 70 + _phase);
                    Diamond(mesh, center, 11, faint);
                    Stroke(mesh, center + Vector2.down * 19, center + Vector2.up * 19, 1.4f, faint);
                }
            }
            else if (_status == StatusKind.Poison)
            {
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < 3; i++)
                        Diamond(mesh, new Vector2(side * (r - i * 6), 21 + i * 20 + _phase), 4 + i, faint);
            }
            else
            {
                // Downward bindings versus broken armor wedges distinguish offence and defence loss.
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < 3; i++)
                    {
                        var center = new Vector2(side * (r - 6), 25 + i * 22 - _phase);
                        if (_status == StatusKind.Sunder)
                        {
                            Stroke(mesh, center + new Vector2(-8, 8), center + new Vector2(2, 1), 3, faint);
                            Stroke(mesh, center + new Vector2(-2, -2), center + new Vector2(9, -10), 3, faint);
                        }
                        else
                        {
                            Stroke(mesh, center + new Vector2(-9, 9), center, 2.6f, faint);
                            Stroke(mesh, center, center + new Vector2(9, 9), 2.6f, faint);
                        }
                    }
            }
        }

        private static string Name(StatusKind status)
        {
            switch (status)
            {
                case StatusKind.Empower: return "OFF+";
                case StatusKind.Guard: return "DEF+";
                case StatusKind.Focus: return "CRIT+";
                case StatusKind.Weaken: return "OFF-";
                case StatusKind.Poison: return "POISON";
                case StatusKind.Sunder: return "DEF-";
                default: return string.Empty;
            }
        }

        private void Diamond(VertexHelper mesh, Vector2 center, float size, Color tint)
        {
            Stroke(mesh, center + Vector2.up * size, center + Vector2.right * size * .65f, 2f, tint);
            Stroke(mesh, center + Vector2.right * size * .65f, center + Vector2.down * size, 2f, tint);
            Stroke(mesh, center + Vector2.down * size, center + Vector2.left * size * .65f, 2f, tint);
            Stroke(mesh, center + Vector2.left * size * .65f, center + Vector2.up * size, 2f, tint);
        }

        private void Quad(VertexHelper mesh, Vector2 min, Vector2 max, Color tint) =>
            Face(mesh, min, new Vector2(min.x, max.y), max, new Vector2(max.x, min.y), tint);

        private void Stroke(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color tint)
        {
            Vector2 delta = (to - from).normalized;
            Vector2 side = new Vector2(-delta.y, delta.x) * width * .5f;
            Face(mesh, from - side, from + side, to + side, to - side, tint);
        }

        private void Face(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int first = mesh.currentVertCount; tint *= color;
            mesh.AddVert(a, tint, Vector2.zero); mesh.AddVert(b, tint, Vector2.zero);
            mesh.AddVert(c, tint, Vector2.zero); mesh.AddVert(d, tint, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2); mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
