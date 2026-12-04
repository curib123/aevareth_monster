using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Authored persistent visual rig. Hit budgets are observations, never timers or combat commands.</summary>
    public sealed class SkillAuraPresentation : MonoBehaviour
    {
        public ElementalVfxPreset Preset;
        public Image[] Bands = Array.Empty<Image>();
        public Image[] Icons = Array.Empty<Image>();
        public ParticleSystem[] Systems = Array.Empty<ParticleSystem>();
        public float OrbitRadius = 145, OrbitHeight = 210, OrbitSpeed = .9f;
        public float ReferenceHeight = 400;
        [Tooltip("Place buffs and debuffs just above the visible monster head.")]
        public bool FollowMonsterHead;
        [Min(0f)] public float HeadGap = 12f;
        private float _visibleTop;
        public AudioSource Voice;
        public AudioClip HitCue, ExitCue;
        [Header("Shield Orbit")]
        public SkillShieldRibbon FrontRibbon, RearRibbon;
        [Range(.25f, .75f)] public float ShieldCenterHeight = .46f;
        [Range(.45f, .8f)] public float ShieldRadiusWidth = .57f;
        [Range(.1f, .45f)] public float ShieldRadiusHeight = .20f;
        [Min(0f)] public float ShieldEdgePadding = 22f;
        [Range(0f, 1f)] public float ShieldCueVolume = .35f;
        private Vector2 _shieldCenter, _shieldRadius;
        private float _shieldStartedAt = float.NegativeInfinity;
        private float _shieldImpactSide = 1f;
        private bool _shieldReflected;
        public bool HasShieldOrbit => FrontRibbon != null && RearRibbon != null;
        private ElementalShieldStyle ShieldStyle => HasShieldOrbit ? FrontRibbon.Style : null;

        [Header("Water Buff")]
        public SkillWaterBuffGraphic FrontWaterBuff, RearWaterBuff;
        [Range(0f, 1f)] public float WaterBuffCueVolume = .35f;
        private Rect _waterBuffBounds;
        private Vector2 _waterBuffHorizontalLimits;
        private float _waterBuffStartedAt = float.NegativeInfinity;
        public bool HasWaterBuff => FrontWaterBuff != null && RearWaterBuff != null;

        private Image _layeredTarget;
        private SpriteRenderer _layeredRenderer;
        private Canvas _frontCanvas, _rearCanvas;

        private int _hits;
        private float _scale = 1, _direction = 1, _lastTime = -1, _hitAt = float.NegativeInfinity;
        private const float ShieldExitCueDelay = .10f;
        private float _exitAt = float.NegativeInfinity;
        private float _shieldExitCueAt = float.PositiveInfinity;
        private bool _exiting;
        public int ObservedHits => _hits;
        public bool IsExiting => _exiting;
        private float _fade = 1f;
        /// <summary>Quiet presentation-only opacity multiplier used while another support replaces this effect.</summary>
        public void SetFade(float fade) => _fade = Mathf.Clamp01(fade);

        private float _sizeScale = 1f;

        public void Fit(float height, bool enemy, float visibleTop = 0f, float sizeScale = 1f)
        {
            _scale = Mathf.Clamp(height / Mathf.Max(1f, ReferenceHeight), .6f, 1.8f);
            _direction = enemy ? -1f : 1f;
            _visibleTop = visibleTop;
            _sizeScale = Mathf.Max(.1f, sizeScale);
        }

        public void SetCounter(int hits)
        {
            if (hits > _hits) _hitAt = float.NegativeInfinity;
            if (HasShieldOrbit && _hits <= 0 && hits > 0)
            {
                RestartShieldOrbit();
                if (_layeredTarget != null) UpdateLayerOrder(FrontRibbon, RearRibbon);
            }
            if (HasWaterBuff && _hits <= 0 && hits > 0) RestartWaterBuff();
            _hits = Mathf.Max(0, hits); _exiting = false;
            _shieldExitCueAt = float.PositiveInfinity;
        }

        public void RestartShieldOrbit()
        {
            if (!HasShieldOrbit) return;
            _shieldStartedAt = _hitAt = float.NegativeInfinity;
        }

        public void FitShieldOrbit(Image target, Rect visible, float minX, float maxX)
        {
            FitLayeredTarget(target);
            _shieldCenter = new Vector2(visible.center.x, Mathf.Lerp(visible.yMin, visible.yMax, ShieldCenterHeight));
            float room = Mathf.Min(_shieldCenter.x - minX, maxX - _shieldCenter.x) - ShieldEdgePadding;
            float width = Mathf.Clamp(visible.width * ShieldRadiusWidth + 12f, 0f, Mathf.Max(0f, room));
            _shieldRadius = new Vector2(width, Mathf.Min(visible.height * ShieldRadiusHeight, width * .89f));
        }

        public void RestartWaterBuff()
        {
            if (!HasWaterBuff) return;
            _waterBuffStartedAt = Time.unscaledTime;
            _hitAt = float.NegativeInfinity;
        }

        public void FitWaterBuff(Image target, Rect visible, float minX, float maxX)
        {
            FitLayeredTarget(target);
            _waterBuffBounds = visible;
            _waterBuffHorizontalLimits = new Vector2(minX, maxX);
        }

        private void FitLayeredTarget(Image target)
        {
            if (_layeredTarget == target) return;
            _layeredTarget = target;
            _layeredRenderer = target != null ? target.GetComponent<BattleMonsterVisual>()?.Renderer : null;
        }

        private void SampleShieldOrbit(float time, bool reducedMotion, bool reducedFlash, float exit, float recoil)
        {
            if (_layeredTarget == null || _shieldRadius.x <= 0f || _shieldRadius.y <= 0f || (_hits <= 0 && !_exiting))
            {
                FrontRibbon.Hide();
                RearRibbon.Hide();
                return;
            }
            if (float.IsNegativeInfinity(_shieldStartedAt)) _shieldStartedAt = time;
            float age = Mathf.Max(0f, time - _shieldStartedAt);
            float opening = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / (ShieldStyle != null ? ShieldStyle.GatherSeconds : .25f)));
            float envelope = opening * (1f - exit) * _fade;
            Vector2 radius = _shieldRadius * (reducedMotion ? 1f : Mathf.Lerp(.63f, 1f, opening));
            float flow = reducedMotion ? 0f : age;
            float reflected = _shieldReflected ? recoil : 0f;
            if (reducedMotion) recoil = exit = 0f;
            FrontRibbon.SetSample(_shieldCenter, radius, flow, envelope, recoil, exit, reducedFlash, _shieldImpactSide, reflected);
            RearRibbon.SetSample(_shieldCenter, radius, flow, envelope, recoil, exit, reducedFlash, _shieldImpactSide, reflected);
            UpdateLayerOrder(FrontRibbon, RearRibbon);
        }

        private void SampleWaterBuff(float time, bool reducedMotion, bool reducedFlash, float exit, float recoil)
        {
            if (_layeredTarget == null || _waterBuffBounds.width <= 0f || _waterBuffBounds.height <= 0f ||
                (_hits <= 0 && !_exiting) || float.IsNegativeInfinity(_waterBuffStartedAt))
            {
                FrontWaterBuff.Hide();
                RearWaterBuff.Hide();
                return;
            }
            float age = Mathf.Max(0f, time - _waterBuffStartedAt);
            if (reducedMotion) recoil = 0f;
            FrontWaterBuff.SetSample(_waterBuffBounds, _waterBuffHorizontalLimits, age, _fade, recoil, exit, reducedMotion, reducedFlash);
            RearWaterBuff.SetSample(_waterBuffBounds, _waterBuffHorizontalLimits, age, _fade, recoil, exit, reducedMotion, reducedFlash);
            UpdateLayerOrder(FrontWaterBuff, RearWaterBuff);
        }

        private void UpdateLayerOrder(Graphic front, Graphic rear)
        {
            // The art socket can swap render order with its opponent during close attacks.
            if (_frontCanvas == null) _frontCanvas = front.GetComponent<Canvas>();
            if (_rearCanvas == null) _rearCanvas = rear.GetComponent<Canvas>();
            Canvas artCanvas = _layeredTarget.canvas;
            int layer = _layeredRenderer != null ? _layeredRenderer.sortingLayerID : (artCanvas != null ? artCanvas.sortingLayerID : 0);
            int order = _layeredRenderer != null ? _layeredRenderer.sortingOrder : (artCanvas != null ? artCanvas.sortingOrder : 0);
            int cameraLayer = _layeredRenderer != null ? _layeredRenderer.gameObject.layer : _layeredTarget.gameObject.layer;
            SetCanvasOrder(_rearCanvas, cameraLayer, layer, order - 1);
            SetCanvasOrder(_frontCanvas, cameraLayer, layer, order + 1);
        }

        private static void SetCanvasOrder(Canvas canvas, int cameraLayer, int layer, int order)
        {
            if (canvas == null) return;
            if (canvas.gameObject.layer != cameraLayer) canvas.gameObject.layer = cameraLayer;
            if (!canvas.overrideSorting) canvas.overrideSorting = true;
            if (canvas.sortingLayerID != layer) canvas.sortingLayerID = layer;
            if (canvas.sortingOrder != order) canvas.sortingOrder = order;
        }

        public void React(float impactSide = 0f, bool reflected = false)
        {
            if (_hits <= 0) return;
            if (HasShieldOrbit)
            {
                _shieldImpactSide = impactSide < 0f ? -1f : 1f;
                _shieldReflected = reflected;
            }
            _hitAt = Time.unscaledTime;
            Play(HitCue, HasShieldOrbit && reflected ? 1.13f : 1f);
        }

        public bool BeginExit()
        {
            if (_exiting) return true;
            _exiting = true;
            _hits = 0;
            _exitAt = Time.unscaledTime;
            float earliestExitCue = _hitAt + ShieldExitCueDelay;
            if (HasShieldOrbit && Voice != null && HitCue != null && Voice.clip == HitCue && Voice.isPlaying &&
                _exitAt < earliestExitCue)
                _shieldExitCueAt = earliestExitCue;
            else Play(ExitCue);
            return true;
        }

        public void Sample(float time, bool reducedMotion, bool reducedFlash)
        {
            if (Preset == null && !HasShieldOrbit && !HasWaterBuff) return;
            float exit = _exiting ? Mathf.Clamp01((Time.unscaledTime - _exitAt) / (ShieldStyle != null ? ShieldStyle.ExpireSeconds : .35f)) : 0;
            float hitAge = Time.unscaledTime - _hitAt;
            float recoil = hitAge >= 0 && hitAge < .45f ? Mathf.Exp(-hitAge * 10) : 0;
            if (HasShieldOrbit || HasWaterBuff)
            {
                if (HasShieldOrbit) SampleShieldOrbit(time, reducedMotion, reducedFlash, exit, recoil);
                else SampleWaterBuff(time, reducedMotion, reducedFlash, exit, recoil);
                AdvanceVoiceAndExit(exit);
                return;
            }
            float alpha = (_hits > 0 || _exiting ? 1 : 0) * (1 - exit) * (reducedFlash ? .4f : 1) * _fade;
            float clock = reducedMotion ? 0 : time;
            for (int i = 0; i < Bands.Length; i++)
            {
                var band = Bands[i]; if (band == null) continue;
                float phase = clock * (Preset.Formation == ElementalFormation.Miasma ? .55f : 1.2f) + i * 2.0944f;
                float rise = Mathf.Repeat(clock * .24f + i / Mathf.Max(1f, Bands.Length), 1);
                bool fire = Preset.Element == MapElement.Fire;
                Vector2 point = fire ? new Vector2(Mathf.Sin(phase) * 50, 30 + rise * 260) :
                    new Vector2(Mathf.Cos(phase) * 45, 35 + i * 54 + Mathf.Sin(phase * .7f) * 14);
                float bandScale = _scale * _sizeScale * (1 + recoil * .12f + exit * .35f);
                if (FollowMonsterHead)
                {
                    var rect=band.rectTransform;
                    bandScale=Mathf.Min(bandScale,
                        Mathf.Min(160f*_sizeScale/Mathf.Max(1f,rect.rect.width),
                            105f*_sizeScale/Mathf.Max(1f,rect.rect.height)));
                    point=new Vector2(Mathf.Sin(phase)*14f*_scale*_sizeScale,
                        _visibleTop+HeadGap*_scale+rect.rect.height*bandScale*.5f+5f);
                    rect.anchoredPosition=point;
                }
                else band.rectTransform.anchoredPosition=point*_scale*_sizeScale;
                band.rectTransform.localScale=Vector3.one*bandScale;
                band.rectTransform.localRotation = Quaternion.Euler(0, 0, fire ? -12 + Mathf.Sin(phase) * 15 : clock * Preset.Spin * .12f + i * 30);
                var color = Color.Lerp(Preset.Primary, Preset.Secondary, i % 2 * .45f);
                color.a = alpha * (fire ? Mathf.Sin(rise * Mathf.PI) * .55f : .19f + .04f * Mathf.Sin(phase));
                band.color = color; band.enabled = alpha > .001f;
            }
            for (int i = 0; i < Icons.Length; i++)
            {
                var icon = Icons[i]; if (icon == null) continue;
                float phase = clock * OrbitSpeed + i * Mathf.PI * 2 / Mathf.Max(1, Icons.Length);
                float depth = Mathf.Sin(phase);
                float kick = recoil * (i == _hits % Mathf.Max(1, Icons.Length) ? 24 : 6);
                float iconScale=_scale*_sizeScale*(.86f+depth*.14f+recoil*.16f);
                if(FollowMonsterHead)
                {
                    iconScale=Mathf.Min(iconScale,
                        70f*_sizeScale/Mathf.Max(1f,icon.rectTransform.rect.height));
                    icon.rectTransform.anchoredPosition=new Vector2(
                        Mathf.Cos(phase)*(36f+kick*.3f)*_scale*_sizeScale*_direction,
                        _visibleTop+HeadGap*_scale+
                        icon.rectTransform.rect.height*iconScale*.5f+5f+
                        (depth+1f)*5f*_scale);
                }
                else
                    icon.rectTransform.anchoredPosition=new Vector2(
                        Mathf.Cos(phase)*(OrbitRadius+kick)*_direction,
                        OrbitHeight+depth*OrbitRadius*.25f)*_scale*_sizeScale;
                icon.rectTransform.localScale=Vector3.one*iconScale;
                icon.rectTransform.localRotation = Quaternion.Euler(0, 0, reducedMotion ? 0 : Mathf.Sin(phase) * 8);
                // Separate authored canvases allow the rear arc to pass behind the sprite.
                var canvas = icon.canvas;
                if (canvas != null && canvas.overrideSorting) canvas.sortingOrder = depth < 0 ? 9 : 14;
                var color = Color.Lerp(Preset.Primary, Color.white, .45f + recoil * .5f);
                color.a = alpha * (.65f + .25f * (depth + 1) * .5f); icon.color = color; icon.enabled = alpha > .001f;
            }
            foreach (var system in Systems)
            {
                if (system == null) continue;
                if (alpha <= 0 || reducedMotion || _exiting) { system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); continue; }
                var transform = system.transform;
                transform.localScale=Vector3.one*(FollowMonsterHead?Mathf.Min(_scale*.6f,1f):_scale);
                if(FollowMonsterHead)
                    transform.localPosition=new Vector3(0f,
                        _visibleTop+HeadGap*_scale+45f,transform.localPosition.z);
                var main = system.main; var color = Preset.Primary; color.a = (reducedFlash ? .16f : .42f) * _fade; main.startColor = color;
                // Auras are ambient visuals, not a gameplay clock. Large forward seeks
                // (or a stalled Android frame) must not simulate hundreds of seconds.
                const float maxParticleStep = 0.1f;
                bool restart = _lastTime < 0 || time < _lastTime;
                float step = restart ? .001f : Mathf.Clamp(time - _lastTime, 0f, maxParticleStep);
                system.Simulate(step, true, restart, false);
            }
            _lastTime = time;
            AdvanceVoiceAndExit(exit);
        }

        private void AdvanceVoiceAndExit(float exit)
        {
            if (Voice != null) { Voice.mute = AevarethUiPreferences.Muted; Voice.volume = CueVolume; }
            if (_exiting && exit < 1f && Time.unscaledTime >= _shieldExitCueAt)
            {
                _shieldExitCueAt = float.PositiveInfinity;
                Play(ExitCue);
            }
            if (_exiting && exit >= 1) { Stop(); transform.parent.gameObject.SetActive(false); }
        }

        public void Stop()
        {
            _hits = 0; _exiting = false; _lastTime = -1; _hitAt = float.NegativeInfinity; _fade = 1f;
            _shieldStartedAt = _waterBuffStartedAt = float.NegativeInfinity;
            _shieldExitCueAt = float.PositiveInfinity;
            if (FrontRibbon != null) FrontRibbon.Hide();
            if (RearRibbon != null) RearRibbon.Hide();
            if (FrontWaterBuff != null) FrontWaterBuff.Hide();
            if (RearWaterBuff != null) RearWaterBuff.Hide();
            foreach (var band in Bands) if (band != null) band.enabled = false;
            foreach (var icon in Icons) if (icon != null) icon.enabled = false;
            foreach (var system in Systems) if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (Voice != null) Voice.Stop();
        }
        private float CueVolume => (HasShieldOrbit ? ShieldCueVolume : HasWaterBuff ? WaterBuffCueVolume : .25f) * AevarethUiPreferences.WorldSfxVolume;

        private void Play(AudioClip clip, float pitch = 1f)
        {
            if (Voice == null || clip == null || AevarethUiPreferences.Muted) return;
            Voice.volume = CueVolume;
            if (HasShieldOrbit || HasWaterBuff)
            {
                Voice.Stop();
                Voice.pitch = pitch;
                Voice.clip = clip;
                Voice.Play();
            }
            else Voice.PlayOneShot(clip);
        }
        private void OnDisable() => Stop();
    }
}
