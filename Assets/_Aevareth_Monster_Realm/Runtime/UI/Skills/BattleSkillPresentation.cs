using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A reusable, stateless cast view. Contains no combat state or damage application.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleSkillPresentation : MonoBehaviour
    {
        [SerializeField] private string _skillId;
        [SerializeField] private MapElement _element;
        [SerializeField] private SkillKind _kind;
        [SerializeField] private int _powerPercent;
        [SerializeField, Range(1f, 8f)] private float _duration = 1.3f;
        [SerializeField] private SkillAuthoredSequence _authoredSequence;
        public SkillAuthoredSequence AuthoredSequence => _authoredSequence;
        public void ConfigureAuthoredSequence(SkillAuthoredSequence sequence) => _authoredSequence = sequence;
        [SerializeField] private BattleSkillGraphic _graphic;
        [SerializeField] private Image _sigil;
        [SerializeField] private Sprite _artwork;
        [SerializeField] private AudioClip[] _cues = new AudioClip[4];
        [SerializeField] private AudioClip _recoveryCue;
        [SerializeField] private SkillVfxLayer _nativeVfx;
        [SerializeField] private SkillCinematicCutIn _cinematicCutIn;
        [SerializeField] private Image _impactFrameImage;
        [SerializeField] private Animator _impactFrameAnimator;
        [SerializeField] private Sprite[] _impactFrames = Array.Empty<Sprite>();
        [SerializeField] private Vector2 _impactFrameSize = new Vector2(420f, 420f);
        [SerializeField] private Color _impactFrameTint = Color.white;
        private bool _cinematicCritical;
        public SkillCinematicCutIn CinematicCutIn => _cinematicCutIn;
        public SkillCinematicProfile CinematicProfile => _cinematicCutIn != null ? _cinematicCutIn.Profile : null;
        public void ConfigureCinematic(SkillCinematicCutIn cutIn) => _cinematicCutIn = cutIn;
        public void ConfigureImpactFrames(Image image, Animator animator, Sprite[] frames)
        {
            _impactFrameImage = image; _impactFrameAnimator = animator; _impactFrames = frames ?? Array.Empty<Sprite>();
            if (_impactFrameImage != null) { _impactFrameImage.raycastTarget = false; _impactFrameImage.color = Color.clear; }
        }
        public void BeginCinematicCaster(Image caster, bool enemy) { if (_cinematicCutIn != null) _cinematicCutIn.BeginCast(caster, enemy); }
        public SkillVfxLayer NativeVfx => _nativeVfx;
        public void ConfigureNative(SkillVfxLayer layer) => _nativeVfx=layer;
        public void BeginCast(int serial,bool critical) { _cinematicCritical = critical; if(_nativeVfx!=null)_nativeVfx.Begin(serial,critical); }
        public AudioClip RecoveryCue => _recoveryCue;

        [SerializeField] private SkillBehavior _behavior;
        [SerializeField] private ArenaAnticipationGraphic _anticipation;
        [SerializeField, Range(.04f, .15f)] private float _preparationTime = .08f;
        [SerializeField, Range(.18f, .8f)] private float _releaseTime = .27f;
        [SerializeField, Range(.45f, .88f)] private float _contactTime = .53f;
        [SerializeField, Range(.72f, .9f)] private float _recoveryTime = .72f;
        [SerializeField, Range(0f, 1f)] private float _cameraStrength = 1f;
        [SerializeField, Range(0f, .18f)] private float _screenIntensity = .08f;

        public float PreparationTime => _preparationTime;
        public float ReleaseTime => _releaseTime;
        public float ContactTime => _contactTime;
        public float RecoveryTime => _recoveryTime;
        public float CameraStrength => Mathf.Clamp01(_cameraStrength);
        public ArenaAnticipationGraphic Anticipation => _anticipation;
        public string SkillId => _skillId;
        public float Duration => Mathf.Clamp(_duration, 1f, 8f);
        public Sprite Artwork => _artwork;
        public IReadOnlyList<AudioClip> Cues => _cues;
        public BattleSkillGraphic Graphic => _graphic;

        public void Configure(BattleSkill skill, BattleSkillGraphic graphic, Image sigil, Sprite artwork,
            AudioClip charge, AudioClip release, AudioClip impact, float duration, AudioClip block = null, AudioClip recovery = null)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            _skillId = skill.Id;
            _element = skill.Element;
            _kind = skill.Kind;
            _powerPercent = skill.PowerPercent;
            _behavior = skill.Behavior;
            if (float.IsNaN(duration) || float.IsInfinity(duration)) throw new ArgumentOutOfRangeException(nameof(duration));
            _duration = Mathf.Clamp(duration, 1f, 8f);
            _graphic = graphic;
            _sigil = sigil;
            _artwork = artwork;
            _cues = new[] { charge, release, impact, block };
            _recoveryCue = recovery;
            if (_sigil != null)
            {
                _sigil.sprite = artwork;
                _sigil.raycastTarget = false;
            }
            ResetEffect();
        }

        public void ConfigureSequence(ArenaAnticipationGraphic anticipation, float preparation, float release,
            float contact, float recovery, float cameraStrength, float screenIntensity)
        {
            if (float.IsNaN(cameraStrength) || float.IsInfinity(cameraStrength) ||
                float.IsNaN(screenIntensity) || float.IsInfinity(screenIntensity))
                throw new ArgumentOutOfRangeException(nameof(cameraStrength), "Presentation strengths must be finite.");
            if (!(preparation >= .04f && preparation < release && release >= .18f && release <= .8f &&
                release < contact && contact >= .45f && contact <= .88f && contact < recovery && recovery <= .95f))
                throw new ArgumentOutOfRangeException(nameof(release), "Cast phases must be ordered and leave recovery time.");
            _anticipation = anticipation;
            _preparationTime = preparation; _releaseTime = release;
            _contactTime = contact; _recoveryTime = recovery;
            _cameraStrength = Mathf.Clamp01(cameraStrength);
            _screenIntensity = Mathf.Clamp(screenIntensity, 0f, .18f);
        }

        /// <summary>Map the authored sequence to the retained geometry/animation phase landmarks.</summary>
        public float CanonicalTime(float time)
        {
            time = float.IsNaN(time) || float.IsInfinity(time) ? 0f : Mathf.Clamp01(time);
            if (time < _preparationTime) return Remap(time, 0f, _preparationTime, 0f, .06f);
            if (time < _releaseTime) return Remap(time, _preparationTime, _releaseTime, .06f, .27f);
            if (time < _contactTime) return Remap(time, _releaseTime, _contactTime, .27f, .53f);
            if (time < _recoveryTime) return Remap(time, _contactTime, _recoveryTime, .53f, .72f);
            return Remap(time, _recoveryTime, 1f, .72f, 1f);
        }

        public float LocalTime(float canonical)
        {
            canonical = Mathf.Clamp01(canonical);
            if (canonical < .06f) return Remap(canonical, 0f, .06f, 0f, _preparationTime);
            if (canonical < .27f) return Remap(canonical, .06f, .27f, _preparationTime, _releaseTime);
            if (canonical < .53f) return Remap(canonical, .27f, .53f, _releaseTime, _contactTime);
            if (canonical < .72f) return Remap(canonical, .53f, .72f, _contactTime, _recoveryTime);
            return Remap(canonical, .72f, 1f, _recoveryTime, 1f);
        }

        private static float Remap(float time, float start, float end, float from, float to) =>
            Mathf.Lerp(from, to, Mathf.InverseLerp(start, end, time));

        public void Sample(Vector2 from, Vector2 to, float normalizedTime, bool reducedMotion, bool blocked)
        {
            if (_authoredSequence != null)
                _authoredSequence.Sample(from, to, normalizedTime, Duration, ReleaseTime, ContactTime, reducedMotion, AevarethUiPreferences.ReducedFlash, blocked);
            float time = CanonicalTime(normalizedTime);
            if (_cinematicCutIn != null) _cinematicCutIn.Sample(time, reducedMotion, AevarethUiPreferences.ReducedFlash, _cinematicCritical);
            if(_nativeVfx!=null)_nativeVfx.Sample(from,to,time,reducedMotion,blocked,AevarethUiPreferences.ReducedFlash);
            SampleImpactFrames(from,to,time,reducedMotion,AevarethUiPreferences.ReducedFlash);
            if (_anticipation != null) _anticipation.Sample(_element, time, AevarethUiPreferences.ReducedFlash ? Mathf.Min(.025f, _screenIntensity) : _screenIntensity, reducedMotion);
            if (_graphic != null)
            {
                _graphic.canvasRenderer.SetAlpha(AevarethUiPreferences.ReducedFlash ? (_nativeVfx != null ? .24f : .30f) : (_nativeVfx != null ? .42f : 1f));
                _graphic.ConfigureBehavior(_behavior);
                _graphic.Present(_element, _kind, from, to, time, _powerPercent, reducedMotion, blocked);
            }
            if (_sigil == null) return;
            // The glyph is local artwork, kept below the effects mesh and away from HUD text.
            bool self = _kind == SkillKind.Buff || _kind == SkillKind.Shield;
            float fade = time < 0.27f ? Mathf.Sin(time / 0.27f * Mathf.PI) :
                self ? Mathf.Sin(Mathf.Clamp01((time - 0.27f) / 0.73f) * Mathf.PI) * 0.65f : 0f;
            Vector2 point = self && time > 0.27f ? to : from;
            RectTransform root = (RectTransform)transform;
            _sigil.rectTransform.anchoredPosition = root.rect.min +
                Vector2.Scale(point / new Vector2(1080f, 1920f), root.rect.size);
            _sigil.rectTransform.localRotation = Quaternion.Euler(0, 0, reducedMotion ? 0f : time * 35f);
            _sigil.rectTransform.localScale = Vector3.one * (reducedMotion ? 1f : 0.85f + time * 0.5f);
            _sigil.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fade) * (AevarethUiPreferences.ReducedFlash ? .24f : .8f));
        }

        public AudioClip Cue(int index) => index >= 0 && index < _cues.Length ? _cues[index] : null;

        private void SampleImpactFrames(Vector2 from, Vector2 to, float time, bool reducedMotion, bool reducedFlash)
        {
            if (_impactFrameImage == null || _impactFrames == null || _impactFrames.Length == 0) return;
            const float start = .29f, contact = .53f, end = .91f;
            if (time < start || time >= end || (reducedMotion && time < contact))
            { _impactFrameImage.color = Color.clear; return; }
            // Frames 0 and 1 build during release; frame 2 is the authored impact.
            // A tiny offset keeps the impact key stable at the contact boundary.
            const float impactFrame = 2.001f / 6f;
            float approach = Mathf.InverseLerp(start, contact, time);
            float recovery = Mathf.InverseLerp(contact, end, time);
            float frame = reducedMotion ? impactFrame : time < contact
                ? Mathf.Min(Mathf.Lerp(0f, 2f / 6f, approach), 2f / 6f - .00001f)
                : Mathf.Lerp(impactFrame, .999f, recovery);
            int frameIndex = Mathf.Clamp(Mathf.FloorToInt(frame * _impactFrames.Length), 0, _impactFrames.Length - 1);
            // The serialized frame array is the runtime clock's source of truth.
            // Stop automatic Animator evaluation so it cannot overwrite this frame
            // after the coroutine yields; the authored controller remains available
            // for Editor preview and each sprite remains editable in the Inspector.
            if (Application.isPlaying && _impactFrameAnimator != null && _impactFrameAnimator.enabled)
                _impactFrameAnimator.enabled = false;
            _impactFrameImage.sprite = _impactFrames[frameIndex];
            var root = (RectTransform)transform; var rect = _impactFrameImage.rectTransform;
            bool self = _kind == SkillKind.Buff || _kind == SkillKind.Shield;
            Vector2 point = self ? from : time < contact
                ? _nativeVfx != null ? _nativeVfx.DeliveryPoint(from, to, time)
                    : Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, approach))
                : to;
            rect.anchoredPosition = root.rect.min + Vector2.Scale(point / new Vector2(1080f, 1920f), root.rect.size);
            Vector2 size = new Vector2(Mathf.Max(1f, _impactFrameSize.x), Mathf.Max(1f, _impactFrameSize.y));
            rect.sizeDelta = Vector2.Scale(size, root.rect.size / new Vector2(1080f, 1920f));
            rect.localScale = new Vector3(from.x > to.x ? -1f : 1f, 1f, 1f);
            float fadeIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, .32f, time));
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.80f, end, time));
            float opacity = fadeIn * fadeOut * (reducedFlash ? .22f : .86f);
            Color tint = _impactFrameTint; tint.a *= opacity; _impactFrameImage.color = tint;
        }

        public void ResetEffect()
        {
            if (_authoredSequence != null) _authoredSequence.ResetEffect();
            _cinematicCritical = false;
            if (_impactFrameImage != null) { _impactFrameImage.color = Color.clear; _impactFrameImage.rectTransform.localScale = Vector3.one; }
            if (_cinematicCutIn != null) _cinematicCutIn.ResetEffect();
            if(_nativeVfx!=null)_nativeVfx.ResetEffect();
            if (_graphic != null) _graphic.ResetEffect();
            if (_anticipation != null) _anticipation.ResetEffect();
            if (_sigil == null) return;
            _sigil.color = Color.clear;
            _sigil.rectTransform.localScale = Vector3.one;
            _sigil.rectTransform.localRotation = Quaternion.identity;
        }

        private void OnDisable() => ResetEffect();
    }
}
