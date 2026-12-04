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
        [SerializeField] private SkillPersistentArtwork _artwork;
        [SerializeField] private SkillAuraPresentation _aura;
        [SerializeField] private MonsterEnergyVfx _energy;
        [SerializeField] private SkillBuffHitIndicators _buffIndicators;
        public SkillBuffHitIndicators BuffIndicators => _buffIndicators;
        public void ConfigureBuffIndicators(SkillBuffHitIndicators indicators) => _buffIndicators = indicators;
        public MonsterEnergyVfx Energy => _energy;
        public void ConfigureEnergy(MonsterEnergyVfx energy) => _energy = energy;
        public void BindEnergy(Image target, string styleId) => _energy?.Bind(target, styleId, true);
        public SkillAuraPresentation Aura => _aura;
        public void ConfigureAura(SkillAuraPresentation aura) => _aura = aura;
        private int _turns, _shieldHp;
        private bool _hitBased;
        private Vector2 _badge;
        private float _headTop;
        private int _badgeIndex, _badgeCount=1;
        private const float HeadBadgeGap=12f;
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
        /// <summary>True for a shield or a buff; false for a debuff. Used to colour the Battle HUD text.</summary>
        public bool IsBeneficial => _shield || _status < StatusKind.Weaken;
        public SkillPersistentArtwork Artwork => _artwork;
        public bool HasStatus => _turns > 0 && (!_shield || _shieldHp > 0);
        public void ConfigureArtwork(SkillPersistentArtwork artwork) => _artwork=artwork;

        public static bool Supports(BattleSkill skill) => skill != null &&
            (skill.Kind == SkillKind.Shield || ((skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Debuff) && skill.Status != StatusKind.None));

        public const string FallbackResource = "Aevareth/UI/SkillStatusFallback";
        public static SkillStatusPresentation Create(Transform parent, BattleSkill source, Color accent)
        {
            var prefab=Resources.Load<SkillStatusPresentation>(FallbackResource);
            if(prefab!=null)
            {
                var instance=Instantiate(prefab,parent,false);
                instance.ConfigureDesign(source,accent,instance._counter);return instance;
            }
            if (Application.isPlaying) return null;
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
            // Remaining-hit text belongs in the Battle HUD, not on top of or
            // underneath the buff, debuff and shield animations.
            if (_counter != null) _counter.enabled = false;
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
            if (_counter != null) _counter.enabled = false;
        }

        public void SetStatus(int turns, int shieldHp, int badgeIndex, int badgeCount, float radius, bool hitBased = false)
        {
            // Combat says this effect is still active, so any earlier replacement fade no longer applies.
            if (IsReplacing) CancelReplaceFade();
            _turns = Mathf.Max(0, turns); _shieldHp = _shield ? Mathf.Max(0, shieldHp) : 0;
            _hitBased = hitBased;
            _radius = Mathf.Clamp(radius, 80f, 180f);
            SetBadgeLayout(badgeIndex,badgeCount);
            UpdateCounterText();
            gameObject.SetActive(_turns > 0 && (!_shield || _shieldHp > 0));
            UpdateArtworkCounters();
            SetVerticesDirty();
        }

        internal void SetBuffHitCount(int remaining)
        {
            bool consumed = remaining < _turns;
            _turns = remaining;
            UpdateCounterText();
            UpdateArtworkCounters();
            if (consumed) ReactToHit();
        }

        private void UpdateCounterText()
        {
            if (_counter == null) return;
            string remaining = _turns + (_hitBased ? (_turns == 1 ? " hit left" : " hits left") :
                (_turns == 1 ? " turn left" : " turns left"));
            _counter.text = _shield ? "Shield " + _shieldHp + " HP · " + remaining : Name(_status) + " · " + remaining;
        }

        private void UpdateArtworkCounters()
        {
            bool useIndicators = _buffIndicators != null && _hitBased;
            _buffIndicators?.SetCount(useIndicators ? _turns : 0);
            if (_artwork != null) _artwork.SetCounter(_turns, useIndicators);
            if (_aura != null) _aura.SetCounter(_turns);
        }

        /// <summary>Follow the visible monster head while preserving badge rows and text.</summary>
        public void SetHeadAnchor(float visibleTop)
        {
            if (Mathf.Abs(_headTop - visibleTop) < .1f) return;
            _headTop = visibleTop;
            SetBadgeLayout(_badgeIndex,_badgeCount);
        }

        public void SetBadgeLayout(int badgeIndex,int badgeCount)
        {
            _badgeIndex=badgeIndex;
            _badgeCount=Mathf.Max(1,badgeCount);
            int row=badgeIndex/4;
            int rowCount=Mathf.Min(4,_badgeCount-row*4);
            // The badge's bottom edge is only 12 pixels above the silhouette.
            // Additional rows rise upward, never into the monster's body.
            _badge=new Vector2((badgeIndex%4-(rowCount-1)*.5f)*98f,
                _headTop+HeadBadgeGap+15f+row*38f);
            if(_counter!=null)_counter.rectTransform.anchoredPosition=_badge;
            SetVerticesDirty();
        }

        /// <summary>Animate an already visible hit-limited marker without reading a future combat snapshot.</summary>
        public void ReactToHit(float impactSide = 0f, bool reflected = false)
        {
            if (HasStatus && gameObject.activeSelf) _energy?.React();
            if (_hitBased && _turns > 0 && gameObject.activeSelf)
            {
                _lastHitTime = Time.unscaledTime;
                if(_artwork!=null)_artwork.React();
                if (_aura != null) _aura.React(impactSide, reflected);
            }
        }

        private float _replaceFadeAt = float.NegativeInfinity, _replaceFadeSeconds;
        /// <summary>True while another support is replacing this effect with a short, silent fade-out.</summary>
        public bool IsReplacing => _replaceFadeAt > float.NegativeInfinity;
        public bool ReplaceFadeFinished => IsReplacing && Time.unscaledTime - _replaceFadeAt >= _replaceFadeSeconds;

        /// <summary>Starts the quiet fade that precedes a replacement. Counters and combat state are untouched.</summary>
        public void BeginReplaceFade(float seconds)
        {
            if (IsReplacing || !gameObject.activeSelf || !HasStatus) return;
            _replaceFadeAt = Time.unscaledTime; _replaceFadeSeconds = Mathf.Max(.01f, seconds);
        }

        /// <summary>Returns the effect to full opacity, for example when the replacing cast is rejected.</summary>
        public void CancelReplaceFade()
        {
            _replaceFadeAt = float.NegativeInfinity;
            if (_artwork != null) _artwork.SetFade(1f);
            if (_aura != null) _aura.SetFade(1f);
            if (_energy != null) _energy.SetFade(1f);
        }

        public void Sample(float time, bool reducedMotion, bool reducedFlash)
        {
            float fade = IsReplacing ? 1f - Mathf.Clamp01((Time.unscaledTime - _replaceFadeAt) / _replaceFadeSeconds) : 1f;
            // The existing effect can fade in anticipation. Keep its charges until replacement is confirmed.
            bool dissolving = _buffIndicators != null && _buffIndicators.Sample(time, reducedMotion, reducedFlash, 1f);
            if(_artwork!=null){_artwork.SetFade(fade);_artwork.Sample(time,reducedMotion,reducedFlash);}
            if (_aura != null) { _aura.SetFade(fade); _aura.Sample(time,reducedMotion,reducedFlash); }
            if (_energy != null)
            {
                _energy.SetFade(fade); _energy.Sample(time, reducedMotion, reducedFlash);
                if (!HasStatus && _energy.Finished && _artwork == null && _aura == null && !dissolving) gameObject.SetActive(false);
            }
            if (_buffIndicators != null && !HasStatus && !dissolving && _aura == null &&
                (_artwork == null || !_artwork.IsExiting) && (_energy == null || _energy.Finished))
                gameObject.SetActive(false);
            if (_phase == 0f && _quiet == reducedFlash) return;
            _phase = 0f; _quiet = reducedFlash; SetVerticesDirty();
        }

        public void ClearStatus()
        {
            _replaceFadeAt = float.NegativeInfinity;
            _buffIndicators?.Clear();
            if(_artwork!=null)_artwork.Stop();
            if (_aura != null) _aura.Stop();
            if (_energy != null) _energy.Stop();
            _turns = _shieldHp = 0; _phase = 0; _hitBased = false; _lastHitTime = float.NegativeInfinity;
            if (_counter != null) _counter.text = string.Empty;
            SetVerticesDirty();
        }

        public bool EndStatus()
        {
            _buffIndicators?.SetCount(0);
            bool buffExit = _buffIndicators != null && _buffIndicators.IsDissolving;
            bool energyExit = _energy != null && _energy.BeginExit();
            if (_aura != null)
            {
                _turns = _shieldHp = 0;
                if (_counter != null) _counter.text = string.Empty;
                SetVerticesDirty(); return _aura.BeginExit() || buffExit;
            }
            if(_artwork==null)
            {
                _turns = _shieldHp = 0;
                if (_counter != null) _counter.text = string.Empty;
                return energyExit || buffExit;
            }
            if(_artwork.IsExiting)return true;
            _turns=_shieldHp=0;
            if(_counter!=null)_counter.text=string.Empty;
            SetVerticesDirty();
            return _artwork.BeginExit() || energyExit || buffExit;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            // Only the original animation artwork remains above the monster.
            // The text and badge background have moved to the shared HUD above
            // Retreat/Switch. No duplicate badge or second circle is rendered.
            mesh.Clear();

        }

        private string Name(StatusKind status)
        {
            var source = BattleSkills.Find(_sourceSkillId);
            if (source != null && source.SupportCriticalPoints < 0)
                return source.SupportOffencePercent < 0 ? "Attack / Critical Down" : "Critical Down";
            switch (status)
            {
                case StatusKind.Empower: return "Attack Up";
                case StatusKind.Guard: return "Defense Up";
                case StatusKind.Focus: return "Critical Up";
                case StatusKind.Weaken: return "Attack Down";
                case StatusKind.Poison: return "Poison";
                case StatusKind.Sunder: return "Defense Down";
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
