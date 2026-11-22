using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Owns the battle-only ambient clock; combat state remains owned by BattleScreen.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleEnvironmentMotion : MonoBehaviour
    {
        private const float SampleInterval = 1f / 30f;

        [SerializeField] private BattleScreen _owner;
        [SerializeField] private BattleBackdropMesh _backdrop;
        [SerializeField] private BattleAtmosphereGraphic _distantEffects;
        [SerializeField] private BattleAtmosphereGraphic _foregroundEffects;
        [SerializeField] private MapElement _element;

        private float _phase;
        private float _sampleClock;
        private bool _animating;
        private bool _previewing;

        public float Phase => _phase;
        public MapElement Element => _element;
        public bool IsAnimating => _animating;
        internal RectTransform PaintingTransform => _backdrop != null ? _backdrop.transform as RectTransform : null;

        public void Configure(MapDefinition map, Vector2 enemyGround, Vector2 playerGround)
        {
            _element = map != null ? map.Element : MapElement.Grass;
            if (_backdrop != null)
            {
                var stage=_owner!=null?_owner.GetComponent<BattleStageLayout>():null;
                var target=_backdrop.transform as RectTransform;
                if(stage!=null&&target!=null&&target.rect.width>0&&target.rect.height>0)
                {
                    var scale=new Vector2(1080f/target.rect.width,1920f/target.rect.height);
                    _backdrop.Configure(Vector2.Scale(stage.ProjectToParent(enemyGround,target),scale),Vector2.Scale(stage.ProjectToParent(playerGround,target),scale));
                }
                else _backdrop.Configure(enemyGround,playerGround);
            }
            ConfigureLayer(_distantEffects, false, enemyGround, playerGround);
            ConfigureLayer(_foregroundEffects, true, enemyGround, playerGround);
            ResetMotion();
        }

        /// <summary>Deterministic authoring sample, independent of editor time or an encounter.</summary>
        public void PreviewAt(float time)
        {
            _phase = !float.IsNaN(time) && !float.IsInfinity(time) ? Mathf.Max(0f, time) : 0f;
            _sampleClock = 0f;
            _animating = false;
            _previewing = true;
            ApplySample(_phase, 1f);
        }

        private void OnEnable() => ResetMotion();
        private void OnDisable() => ResetMotion();

        private void Update()
        {
            bool active = _owner != null && _owner.isActiveAndEnabled && _owner.State != null
                && (!_owner.State.IsOver || _owner.CapturePresentationPending) && !_owner.ReducedMotion;
            if (!active)
            {
                if (_animating || _previewing) ResetMotion();
                return;
            }

            if (!_animating)
            {
                _phase = 0f;
                _sampleClock = SampleInterval;
                _previewing = false;
                _animating = true;
            }
            _phase += Time.unscaledDeltaTime;
            _sampleClock += Time.unscaledDeltaTime;
            if (_sampleClock < SampleInterval) return;
            _sampleClock %= SampleInterval;
            ApplySample(_phase, 1f);
        }

        private void ConfigureLayer(BattleAtmosphereGraphic layer, bool foreground,
            Vector2 enemyGround, Vector2 playerGround)
        {
            if (layer == null) return;
            layer.Configure(_element, foreground);
            layer.SetGroundContacts(enemyGround, playerGround);
        }

        private void ResetMotion()
        {
            _phase = 0f;
            _sampleClock = 0f;
            _animating = false;
            _previewing = false;
            ApplySample(0f, 0f);
        }

        private void ApplySample(float time, float motion)
        {
            if (_backdrop != null) _backdrop.Sample(time, motion);
            if (_distantEffects != null) _distantEffects.Sample(time, motion);
            if (_foregroundEffects != null) _foregroundEffects.Sample(time, motion);
        }
    }
}
