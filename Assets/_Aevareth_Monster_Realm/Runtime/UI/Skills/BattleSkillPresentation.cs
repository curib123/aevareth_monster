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
        [SerializeField] private Image _impactFrameImage;
        [SerializeField] private Animator _impactFrameAnimator;
        [SerializeField] private Sprite[] _impactFrames = Array.Empty<Sprite>();
        [SerializeField] private Vector2 _impactFrameSize = new Vector2(420f, 420f);
        [SerializeField] private Color _impactFrameTint = Color.white;
        private bool _cinematicCritical;
        private float _impactHeadOffset;
        public IReadOnlyList<Sprite> ContactAtlasFrames => _impactFrames;
        public Image ContactAtlasImage => _impactFrameImage;
        public void ConfigureImpactHeadOffset(float offset) =>
            _impactHeadOffset = Mathf.Max(0f, offset);
        public SkillCinematicCutIn CinematicCutIn => _cinematicCutIn;
        public SkillCinematicProfile CinematicProfile => _cinematicCutIn != null ? _cinematicCutIn.Profile : null;
        public void ConfigureCinematic(SkillCinematicCutIn cutIn) => _cinematicCutIn = cutIn;
        public void ConfigureImpactFrames(Image image, Animator animator, Sprite[] frames)
        {
            _impactFrameImage = image; _impactFrameAnimator = animator; _impactFrames = frames ?? Array.Empty<Sprite>();
            if (_impactFrameImage != null) { _impactFrameImage.raycastTarget = false; _impactFrameImage.color = Color.clear; }
        }
        public void ConfigureImpactFrames(Image image, Animator animator, Sprite[] frames, Vector2 size)
        {
            ConfigureImpactFrames(image, animator, frames);
            _impactFrameSize = new Vector2(Mathf.Max(1f, size.x), Mathf.Max(1f, size.y));
        }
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
            if (_authoredSequence != null)
                foreach (var track in _authoredSequence.Sprites)
                    if (track.Anchor == SkillAuthoredSequence.Anchor.Target && track.Frames != null &&
                        track.Frames.Length >= hits && track.FramesPerSecond > 0 && Mathf.Abs(track.Start - ContactTime) < .0001f)
                        return track.Start + index / (track.FramesPerSecond * Duration);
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

        public void Sample(Vector2 from, Vector2 to, float normalizedTime, bool reducedMotion, bool blocked)
        {
            if (_authoredSequence != null)
                _authoredSequence.Sample(from, to, normalizedTime, Duration, ReleaseTime, ContactTime, reducedMotion, AevarethUiPreferences.ReducedFlash, blocked);
            float time = CanonicalTime(normalizedTime);
            if (_cinematicCutIn != null) _cinematicCutIn.Sample(time, reducedMotion, AevarethUiPreferences.ReducedFlash, _cinematicCritical);
            if(_nativeVfx!=null)_nativeVfx.Sample(from,to,time,reducedMotion,blocked,AevarethUiPreferences.ReducedFlash);
            // Contact sprites use the local cast clock, not canonical remapping:
            // their first impact frame is sampled precisely when combat resolves.
            SampleImpactFrames(from,to,normalizedTime,reducedMotion,AevarethUiPreferences.ReducedFlash,blocked);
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

        /// <summary>
        /// Returns the contact sheet index on the *local* presentation clock.
        /// Index zero is the real impact frame, held at the actual damage marker
        /// even on slow frames and during the short impact freeze.
        /// </summary>
        public static bool ContactEffectTargetsCaster(SkillKind kind) =>
            kind==SkillKind.Buff || kind==SkillKind.Shield;

        public static int ContactAtlasFrameIndex(float time,float contact,float end,int count)
        {
            if(count<=0 || time<contact || time>=end || end<=contact)return -1;
            return Mathf.Clamp(Mathf.FloorToInt(
                (time-contact)/Mathf.Max(.00001f,end-contact)*count),0,count-1);
        }

        private void SampleImpactFrames(Vector2 from,Vector2 to,float time,
            bool reducedMotion,bool reducedFlash,bool blocked)
        {
            if(_impactFrameImage==null || _impactFrames==null || _impactFrames.Length==0)return;
            float end=Mathf.Min(.985f,Mathf.Max(_recoveryTime+.065f,_contactTime+.13f));
            int index=ContactAtlasFrameIndex(time,_contactTime,end,_impactFrames.Length);
            if(index<0)
            {
                _impactFrameImage.color=Color.clear;
                return;
            }
            // Prevent a retained Animator from overriding the exact authored frame
            // chosen by the battle clock. Editor-created overlays have no Animator.
            if(Application.isPlaying && _impactFrameAnimator!=null && _impactFrameAnimator.enabled)
                _impactFrameAnimator.enabled=false;
            _impactFrameImage.sprite=_impactFrames[index];
            var root=(RectTransform)transform;
            var rect=_impactFrameImage.rectTransform;
            bool self=ContactEffectTargetsCaster(_kind);
            Vector2 size=new Vector2(Mathf.Max(1f,_impactFrameSize.x),Mathf.Max(1f,_impactFrameSize.y));
            Vector2 point=self?from:to;
            if(self)point.y+=_impactHeadOffset+size.y*.5f+12f;
            rect.anchoredPosition=root.rect.min+
                Vector2.Scale(point/new Vector2(1080f,1920f),root.rect.size);
            rect.sizeDelta=Vector2.Scale(size,root.rect.size/new Vector2(1080f,1920f));
            rect.localScale=new Vector3(!self && from.x>to.x?-1f:1f,1f,1f);
            rect.localRotation=Quaternion.identity;
            // Avoid a second white flash: use the exact transparent atlas colors.
            // Actual rendered contact at t==ContactTime must have nonzero alpha.
            float fade=index>=_impactFrames.Length-2?
                Mathf.Max(.15f,(end-time)/Mathf.Max(.001f,end-_contactTime)):1f;
            float opacity=fade*(reducedFlash?.55f:1f)*(blocked && !self?.45f:1f);
            Color color=_impactFrameTint;
            color.a*=Mathf.Clamp01(opacity);
            _impactFrameImage.color=color;
        }

        public void ResetEffect()
        {
            if (_authoredSequence != null) _authoredSequence.ResetEffect();
            _cinematicCritical = false;
            _impactHeadOffset = 0f;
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
