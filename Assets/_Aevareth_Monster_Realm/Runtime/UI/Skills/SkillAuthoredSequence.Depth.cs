using System;
using UnityEngine;
using UnityEngine.Playables;
using Unity.Cinemachine;

namespace Aevareth.UI
{
    public sealed partial class SkillAuthoredSequence
    {
        [Serializable]
        public sealed class TrailTrack
        {
            public LineRenderer Line;
            public Anchor Anchor = Anchor.Projectile;
            [Range(0, 1)] public float Start = .3f, End = .6f;
            [Range(.01f, .3f)] public float History = .06f;
            public float Width = 12, OrbitRadius;
            public Color Tint = Color.white;
        }

        [Serializable]
        public sealed class MeshTrack
        {
            public MeshRenderer Renderer;
            public Anchor Anchor;
            public Vector2 Size = new Vector2(240, 90), Offset;
            public float Start, End = 1, Spin;
            public Color Tint = Color.white;
            public AnimationCurve Scale = AnimationCurve.EaseInOut(0, .2f, 1, 1.3f);
            [NonSerialized] internal MaterialPropertyBlock Properties;
        }

        public ElementalVfxPreset ElementPreset;
        [Tooltip("Smooth / Medium / High profiles, selected by GraphicsQualityService.Tier. Casts without profiles scale by the tier's particle density.")]
        public SkillVfxQualityProfile[] QualityProfiles = Array.Empty<SkillVfxQualityProfile>();
        public TrailTrack[] Trails = Array.Empty<TrailTrack>();
        public MeshTrack[] Meshes = Array.Empty<MeshTrack>();
        [Tooltip("Manual visual-only Timeline. No gameplay signals or automatic playback.")]
        public PlayableDirector Director;
        [Tooltip("Manually evaluated Cinemachine state is mapped to the arena, keeping portrait HUD controls fixed.")]
        public CinemachineCamera CameraRig;
        public float CameraReferenceSize = 960;
        private double _directorTime = -1;
        private SkillVfxQualityProfile _quality;
        private bool _qualityApplied;
        private int[] _particleCaps;
        private float[] _emissionRates;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private bool AllowsGpuGraph => ElementPreset == null || (_quality != null && _quality.AllowGpuGraph);

        public SkillCinematicFrame EvaluateCamera(float normalizedTime, float duration, bool mirrored)
        {
            EvaluateDirector(normalizedTime, duration);
            var frame = SkillCinematicFrame.Neutral;
            float direction = mirrored ? -1 : 1;
            // Cinemachine 3 is sampled as a manually evaluated virtual rig.
            // Its state contributes to the existing inspector-authored curves,
            // rather than replacing their release/contact timing. Screen-space
            // portrait HUD remains on its own canvas.
            float rigZoom=1f;
            Vector2 rigPan=Vector2.zero;
            float rigTilt=0f;
            if(CameraRig!=null)
            {
                CameraRig.PreviousStateIsValid=false;
                CameraRig.InternalUpdateCameraState(Vector3.up,-1);
                var state=CameraRig.State;
                rigZoom=CameraReferenceSize/Mathf.Max(1f,state.Lens.OrthographicSize);
                var position=transform.InverseTransformPoint(state.GetFinalPosition());
                rigPan=new Vector2(-position.x*direction,-position.y);
                rigTilt=-Mathf.DeltaAngle(0f,
                    (Quaternion.Inverse(transform.rotation)*
                        state.GetFinalOrientation()).eulerAngles.z)*direction;
            }
            frame.Zoom=Mathf.Clamp(rigZoom*CameraZoom.Evaluate(normalizedTime),.94f,1.13f);
            frame.Pan=Vector2.ClampMagnitude(rigPan+
                new Vector2(CameraPanX.Evaluate(normalizedTime)*direction,
                    CameraPanY.Evaluate(normalizedTime)),64f);
            frame.Tilt=Mathf.Clamp(rigTilt+CameraTilt.Evaluate(normalizedTime)*direction,
                -1.5f,1.5f);
            return frame;
        }

        private void EvaluateDirector(float time, float duration)
        {
            if (Director == null || Director.playableAsset == null) return;
            double seconds = time * duration;
            if (_directorTime == seconds) return;
            Director.timeUpdateMode = DirectorUpdateMode.Manual;
            Director.time = seconds; Director.Evaluate(); _directorTime = seconds;
        }

        /// <summary>Impact feedback keeps at least this share of its particles on every tier, so contact always reads.</summary>
        private const float ImpactDensityFloor = .6f;

        private void ApplyQuality()
        {
            if (_qualityApplied) return;
            _qualityApplied = true;
            bool profiled = ElementPreset != null;
            if (profiled && QualityProfiles.Length > 0)
                _quality = QualityProfiles[Mathf.Clamp((int)GraphicsQualityService.Tier, 0, QualityProfiles.Length - 1)];
            float density = GraphicsQualityService.ParticleDensity;
            // High keeps every authored budget untouched; only profiled casts and lower tiers change anything.
            if (!profiled && density >= .999f) return;
            int total = Particles.Length + ImpactParticles.Length;
            if (_particleCaps == null || _particleCaps.Length != total)
            { _particleCaps = new int[total]; _emissionRates = new float[total]; }
            for (int i = 0; i < total; i++)
            {
                var track = i < Particles.Length ? Particles[i] : ImpactParticles[i - Particles.Length];
                if (track.System == null) continue;
                var main = track.System.main; var emission = track.System.emission;
                _particleCaps[i] = main.maxParticles; _emissionRates[i] = emission.rateOverTimeMultiplier;
                if (profiled)
                {
                    main.maxParticles = Mathf.Min(main.maxParticles, _quality != null ? _quality.ParticleCap : 48);
                    emission.rateOverTimeMultiplier *= _quality != null ? _quality.EmissionScale : .65f;
                    continue;
                }
                // Secondary tracks thin out with the tier; impact tracks keep a readable floor. Timing never changes.
                float share = i < Particles.Length ? density : Mathf.Max(density, ImpactDensityFloor);
                main.maxParticles = Mathf.Max(1, Mathf.CeilToInt(main.maxParticles * share));
                emission.rateOverTimeMultiplier *= share;
            }
        }

        private void SampleDepth(Vector2 caster, Vector2 launch, Vector2 target, Vector2 projectile,
            float time, float duration, float release, float contact, float direction, bool reduced, bool softFlash)
        {
            ApplyQuality();
            EvaluateDirector(time, duration);
            int trailIndex = 0;
            foreach (var track in Trails)
            {
                if (track.Line == null) continue;
                bool visible = time >= track.Start && time < track.End && !reduced &&
                    (_quality == null || trailIndex < _quality.DecorativeLayers);
                trailIndex++;
                track.Line.enabled = visible;
                if (!visible) { track.Line.positionCount = 0; continue; }
                int count = _quality != null ? _quality.TrailPoints : 16;
                track.Line.positionCount = count;
                for (int i = 0; i < count; i++)
                {
                    float sample = Mathf.Max(track.Start, time - track.History * (1f - i / (float)(count - 1)));
                    Vector2 point;
                    if (track.OrbitRadius > 0)
                    {
                        float angle = sample * (ElementPreset != null ? ElementPreset.Spin : 180) * Mathf.Deg2Rad * 3;
                        point = Point(track.Anchor, caster, target, projectile) + new Vector2(Mathf.Cos(angle) * track.OrbitRadius * direction, Mathf.Sin(angle) * track.OrbitRadius * .32f);
                    }
                    else point = ProjectilePoint(launch, target, sample, release, contact);
                    Vector2 local = Local(point);
                    track.Line.SetPosition(i, new Vector3(local.x, local.y, -.12f));
                }
                track.Line.widthMultiplier = track.Width * EffectScale * _rect.rect.width / 1080f;
                var tint = track.Tint; tint.a *= (softFlash ? .3f : .8f) * Mathf.Clamp01((track.End - time) / .04f);
                var tail = tint; tail.a = 0;
                track.Line.startColor = tail; track.Line.endColor = tint;
            }
            foreach (var track in Meshes)
            {
                if (track.Renderer == null) continue;
                bool visible = time >= track.Start && time < track.End;
                track.Renderer.enabled = visible;
                if (!visible) continue;
                float age = Mathf.InverseLerp(track.Start, track.End, time);
                // Like sprites and particle emitters, authored mesh offsets follow the
                // caster's facing; a positive X offset must not stay screen-right
                // when the same skill is cast from the enemy side.
                Vector2 offset = new Vector2(track.Offset.x * direction, track.Offset.y);
                Vector2 local = Local(Point(track.Anchor, caster, target, projectile) + offset);
                var transform = track.Renderer.transform;
                transform.localPosition = new Vector3(local.x, local.y, -.08f);
                float scale = track.Scale.Evaluate(age);
                transform.localScale = new Vector3(track.Size.x * EffectScale * _rect.rect.width / 1080f * scale,
                    track.Size.y * EffectScale * _rect.rect.height / 1920f * scale, 1);
                transform.localRotation = Quaternion.Euler(0, 0, reduced ? 0 : age * track.Spin * direction);
                if (track.Properties == null) track.Properties = new MaterialPropertyBlock();
                var tint = track.Tint; tint.a *= Mathf.Sin(age * Mathf.PI) * (softFlash ? .22f : .7f);
                track.Properties.SetColor(BaseColorId, tint); track.Renderer.SetPropertyBlock(track.Properties);
            }
        }

        private void ResetDepth()
        {
            foreach (var track in Trails) if (track.Line != null) { track.Line.enabled = false; track.Line.positionCount = 0; }
            foreach (var track in Meshes) if (track.Renderer != null) track.Renderer.enabled = false;
            if (Director != null) { Director.Stop(); Director.time = 0; }
            _directorTime = -1;
            if (_qualityApplied && _particleCaps != null)
            {
                for (int i = 0; i < _particleCaps.Length; i++)
                {
                    var track = i < Particles.Length ? Particles[i] : ImpactParticles[i - Particles.Length];
                    if (track.System == null || _particleCaps[i] <= 0) continue;
                    var main = track.System.main; main.maxParticles = _particleCaps[i];
                    var emission = track.System.emission; emission.rateOverTimeMultiplier = _emissionRates[i];
                }
            }
            _qualityApplied = false; _quality = null;
        }
    }
}
