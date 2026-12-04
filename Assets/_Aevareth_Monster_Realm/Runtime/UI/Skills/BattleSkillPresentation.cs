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
        [SerializeField] private AudioClip _comboImpactCue;
        [SerializeField] private AudioClip[] _impactStrikeCues = Array.Empty<AudioClip>();
        [SerializeField] private AudioClip[] _blockStrikeCues = Array.Empty<AudioClip>();
        public IReadOnlyList<AudioClip> ImpactStrikeCues => _impactStrikeCues;
        public IReadOnlyList<AudioClip> BlockStrikeCues => _blockStrikeCues;
        public void ConfigureStrikeCues(AudioClip[] impact, AudioClip[] block)
        { _impactStrikeCues = impact; _blockStrikeCues = block; }
        public AudioClip StrikeCue(bool blocked, int index)
        {
            var clips = blocked ? _blockStrikeCues : _impactStrikeCues;
            return clips != null && index >= 0 && index < clips.Length && clips[index] != null ? clips[index] : Cue(blocked ? 3 : 2);
        }
        [SerializeField] private SkillVfxLayer _nativeVfx;
        [SerializeField] private SkillCinematicCutIn _cinematicCutIn;
        private bool _cinematicCritical;
        public SkillCinematicCutIn CinematicCutIn => _cinematicCutIn;
        public SkillCinematicProfile CinematicProfile => _cinematicCutIn != null ? _cinematicCutIn.Profile : null;
        public void ConfigureCinematic(SkillCinematicCutIn cutIn) => _cinematicCutIn = cutIn;
        public void BeginCinematicCaster(Image caster, bool enemy) { if (_cinematicCutIn != null) _cinematicCutIn.BeginCast(caster, enemy); }
        public SkillVfxLayer NativeVfx => _nativeVfx;
        public void ConfigureNative(SkillVfxLayer layer) => _nativeVfx=layer;
        public void BeginCast(int serial,bool critical) { _cinematicCritical = critical; if(_nativeVfx!=null)_nativeVfx.Begin(serial,critical); }
        public AudioClip RecoveryCue => _recoveryCue;
        public AudioClip ComboImpactCue => _comboImpactCue;
        public void ConfigureComboImpactCue(AudioClip clip) => _comboImpactCue = clip;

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

        public float StrikeTime(int index, int hits)
        {
            if (index <= 0) return ContactTime;
            var markers = _authoredSequence != null ? _authoredSequence.StrikeMarkers : null;
            if (markers != null && index < markers.Length) return markers[index];
            return Mathf.Lerp(ContactTime, RecoveryTime, index / (float)Mathf.Max(1, hits));
        }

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

        public void Sample(Vector2 from, Vector2 to, float normalizedTime, bool reducedMotion, bool blocked, Vector2? targetGround = null)
        {
            if (_authoredSequence != null)
                _authoredSequence.Sample(from, to, normalizedTime, Duration, ReleaseTime, ContactTime, reducedMotion,
                    AevarethUiPreferences.ReducedFlash, blocked, targetGround);
            float time = CanonicalTime(normalizedTime);
            if (_cinematicCutIn != null) _cinematicCutIn.Sample(time, reducedMotion, AevarethUiPreferences.ReducedFlash, _cinematicCritical);
            if(_nativeVfx!=null)_nativeVfx.Sample(from,to,time,reducedMotion,blocked,AevarethUiPreferences.ReducedFlash);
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

        public void ResetEffect()
        {
            if (_authoredSequence != null) _authoredSequence.ResetEffect();
            _cinematicCritical = false;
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
