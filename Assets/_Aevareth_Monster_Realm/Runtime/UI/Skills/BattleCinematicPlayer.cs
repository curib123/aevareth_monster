using System.Collections;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Short, cancellable arena choreography. Never owns or advances battle rules.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleCinematicPlayer : MonoBehaviour
    {
        public readonly struct ImpactResult
        {
            public readonly bool Accepted, Critical, Combo, DebuffBlocked;
            public readonly int Damage;
            public readonly bool? DebuffApplied;
            public ImpactResult(bool accepted, int damage, bool critical, bool combo = false, bool debuffBlocked = false, bool? debuffApplied = null)
            { Accepted = accepted; Damage = damage; Critical = critical; Combo = combo; DebuffBlocked = debuffBlocked; DebuffApplied = debuffApplied; }
        }
        private static string MutedPreference => AevarethUiPreferences.MutedKey;
        private static string MotionPreference => AevarethUiPreferences.ReducedMotionKey;
        public const float ReleaseTime = 0.27f;
        public const float ContactTime = 0.53f;
        /// <summary>Normal attack hold baked into skill cues. Authored Multi-Hit keeps this timing in every mode;
        /// other attacks retain their critical/reduced-motion timing, and self buffs/shields have no hold.</summary>
        public const float ImpactHoldSeconds = 0.065f;
        public const float CriticalImpactHoldSeconds = 0.10f;

        [SerializeField] private BattleSkillPresentationCatalog _catalog;
        [SerializeField] private RectTransform _arena;
        [SerializeField] private RectTransform _effectRoot;
        [SerializeField] private AudioSource _audio;
        [SerializeField] private Text _feedback;
        [SerializeField] private Button _muteButton;
        [SerializeField] private Button _motionButton;
        [SerializeField] private Text _muteLabel;
        [SerializeField] private Text _motionLabel;

        private readonly Dictionary<string, BattleSkillPresentation> _instances =
            new Dictionary<string, BattleSkillPresentation>(System.StringComparer.Ordinal);
        private BattleSkillPresentation _active;
        private BattleStageLayout _layout;
        private Image _caster;
        private Image _target;
        private Pose _casterPose;
        private Pose _targetPose;
        private Pose _arenaPose;
        private Pose _feedbackPose;
        private Vector2 _strikeDelta;
        private Vector2 _feedbackPosition;
        private Color _casterColor;
        private Color _targetColor;
        private int _generation;
        private bool _muted;
        private bool _reducedMotion;
        private bool _persistPreferences = true;
        private Button _boundMute;
        private Button _boundMotion;
        [SerializeField] private AudioSource[] _voices;
        private float _baseVoiceVolume;
        private float _worldSfxVolume = 1f;
        private float[] _voiceLevels;
        private int[] _voicePhases;
        public BattleSkillPresentationCatalog Catalog => _catalog;

        public bool IsPlaying { get; private set; }
        public bool HasImpacted { get; private set; }
        public float NormalizedTime { get; private set; }
        /// <summary>Real seconds until this cast's impact marker; zero once it has fired, infinity until the cast clock starts.</summary>
        public float SecondsUntilImpact { get; private set; } = float.PositiveInfinity;
        public BattleSkillGraphic ActiveGraphic => _active != null ? _active.Graphic : null;
        public bool Muted
        {
            get => _muted;
            set
            {
                _muted = value;
                SetVoiceMute(value);
                SavePreference(MutedPreference, value);
                RefreshLabels();
            }
        }
        public bool ReducedMotion
        {
            get => _reducedMotion;
            set
            {
                _reducedMotion = value;
                // Switching during a cast takes effect immediately, without cancelling the turn.
                if (value && IsPlaying) RestorePoses();
                SavePreference(MotionPreference, value);
                RefreshLabels();
            }
        }

        public void Configure(BattleSkillPresentationCatalog catalog, RectTransform arena,
            RectTransform effectRoot, bool persistPreferences = true)
        {
            ResetPresentation();
            _catalog = catalog;
            _arena = arena;
            _effectRoot = effectRoot;
            _persistPreferences = persistPreferences;
        }

        public IEnumerator PlaySkill(BattleSkill skill, Image caster, Image target,
            BattleStageLayout layout, bool enemyCaster, int damage, bool critical,
            System.Func<ImpactResult> resolveAtImpact = null, bool combo = false,
            System.Func<int, ImpactResult> resolveNextStrike = null, bool debuffBlocked = false, bool? debuffApplied = null)
        {
            ResetPresentation();
            if (!isActiveAndEnabled || skill == null || caster == null || target == null ||
                _arena == null || _effectRoot == null || _catalog == null) yield break;
            BattleSkillPresentation prefab = _catalog.Find(skill.Id);
            if (prefab == null) yield break;
            // These short clips are normally imported without preloading so the entire
            // catalog does not decompress at once. Load only this cast's cues before its
            // clock starts; otherwise Unity may begin a first-use cue after its visual hit.
            // Background-loaded artist clips get a bounded wait so combat cannot hang.
            if (!_muted && _audio != null)
            {
                int loadingGeneration = _generation;
                RequestCueAudio(prefab);
                double deadline = Time.realtimeSinceStartupAsDouble + .15;
                while (CueAudioIsLoading(prefab) && Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                    if (loadingGeneration != _generation || !isActiveAndEnabled || caster == null || target == null ||
                        !caster.gameObject.activeInHierarchy || !target.gameObject.activeInHierarchy)
                        yield break;
                }
            }
            if (!_instances.TryGetValue(skill.Id, out _active) || _active == null)
            {
                if (_instances.Count >= 12)
                {
                    string oldest = null;
                    foreach (var instance in _instances)
                    {
                        oldest = instance.Key;
                        if (instance.Value != null) Destroy(instance.Value.gameObject);
                        break;
                    }
                    if (oldest != null) _instances.Remove(oldest);
                }
                _active = Instantiate(prefab, _effectRoot, false);
                _active.name = "Cast " + skill.Id;
                RectTransform rect = _active.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                rect.localScale = Vector3.one;
                _instances[skill.Id] = _active;
            }
            _layout = layout;
            _caster = caster;
            _target = target;
            _casterPose = new Pose(caster.rectTransform);
            _targetPose = new Pose(target.rectTransform);
            _arenaPose = new Pose(_arena);
            PrepareFeedbackRoot(layout);
            if (_feedback != null) _feedbackPose = new Pose(_feedback.rectTransform);
            _casterColor = caster.color;
            _targetColor = target.color;
            bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            bool attacking = skill.Kind == SkillKind.Ranged || skill.Kind == SkillKind.Direct ||
                skill.Kind == SkillKind.Debuff && skill.PowerPercent > 0;
            bool blocked = debuffBlocked || attacking && damage <= 0;
            Vector2 from = layout != null ? self ? layout.HitPoint(caster) : layout.CastPoint(caster) : Center(caster, null);
            Vector2 to = self ? from : layout != null ? layout.HitPoint(target) : Center(target, null);
            Vector2 separation = to - from;
            float distance = separation.magnitude;
            // Only a direct physical strike moves the monster across the battlefield.
            // Ranged shooting casts keep the caster at home and animate their projectile instead.
            _strikeDelta = skill.Kind != SkillKind.Direct ? Vector2.zero :
                layout != null ? layout.DirectStrikeDisplacement(caster, target) :
                separation.normalized * Mathf.Min(distance * .95f, Mathf.Max(0f, distance - 150f));
            _active.gameObject.SetActive(true);
            _active.BeginCast(_generation,critical);
            _active.BeginCinematicCaster(caster, enemyCaster);
            if (_active.AuthoredSequence != null)
                _active.AuthoredSequence.ConfigureCasterMotion(_strikeDelta,
                    from - caster.rectTransform.anchoredPosition, enemyCaster,
                    layout != null ? layout.VisualTop(caster).y - from.y : 0f);
            IsPlaying = true;
            int generation = _generation;
            float elapsed = 0f;
            float duration = _active.Duration;
            float releaseTime = _active.ReleaseTime;
            float contactTime = _active.ContactTime;
            float recoveryTime = _active.RecoveryTime;
            bool released = false;
            bool contacted = false;
            bool recovered = false;
            float impactHold = 0f;
            // Later Multi-Hit sprite/audio beats share the normal hold baked into their original cue.
            bool authoredMultiHit = attacking && (skill.Effects?.Hits ?? 1) > 1 && _active.AuthoredSequence != null;
            int hits = authoredMultiHit ? skill.Effects.Hits : 1, nextStrike = 1;
            if (authoredMultiHit && resolveNextStrike != null) _active.AuthoredSequence.LastResolvedStrike = 0;
            PlayCue(_active.Cue(0), skill, 0, false);
            double sampledAt = Time.realtimeSinceStartupAsDouble;
            try
            {
                while (elapsed < duration)
                {
                    if (generation != _generation || !isActiveAndEnabled || _caster == null || _target == null ||
                        !_caster.gameObject.activeInHierarchy || !_target.gameObject.activeInHierarchy)
                        yield break;
                    float time = Mathf.Clamp01(elapsed / duration);
                    if (!released && time >= releaseTime - .000001f)
                    {
                        released = true;
                        time = Mathf.Max(time, releaseTime);
                        PlayCue(_active.Cue(1), skill, 1, false);
                    }
                    if (!contacted && time >= contactTime - .000001f)
                    {
                        contacted = true;
                        // The screen invokes its existing transactional gameplay owner exactly
                        // once here. Later markers publish its secured per-hit snapshots.
                        // Cancel before contact spends nothing; cancel afterward cannot reroll.
                        if (resolveAtImpact != null)
                        {
                            ImpactResult result = resolveAtImpact();
                            if (!result.Accepted || generation != _generation || !isActiveAndEnabled) yield break;
                            damage = result.Damage;
                            critical = result.Critical;
                            combo = result.Combo;
                            debuffApplied = result.DebuffApplied;
                            blocked = result.DebuffBlocked || attacking && damage <= 0;
                        }
                        HasImpacted = true;
                        // Hold only this presentation clock. Combat, input and the rest of the game keep ticking.
                        elapsed = duration * contactTime;
                        time = contactTime;
                        impactHold = authoredMultiHit ? ImpactHoldSeconds :
                            !_reducedMotion && attacking ? critical ? CriticalImpactHoldSeconds : ImpactHoldSeconds : 0f;
                        AudioClip impactCue = blocked ? _active.Cue(3) :
                            combo && _active.ComboImpactCue != null ? _active.ComboImpactCue : _active.Cue(2);
                        if (authoredMultiHit && resolveNextStrike != null) impactCue = _active.StrikeCue(blocked, 0);
                        PlayCue(impactCue, skill, blocked ? 3 : 2, critical);
                        // A damaging hit briefly ducks the battle music under its impact cue.
                        if (attacking && !blocked && !_muted) AevarethAudioDirector.DuckForImpact(critical ? .45f : .55f);
                        ShowFeedback(skill, self ? caster : target, layout, damage, critical, blocked, debuffApplied);
                        // A blocking save must not prepay the impact accent or the next strike.
                        if (resolveAtImpact != null) sampledAt = Time.realtimeSinceStartupAsDouble;
                    }
                    if (contacted && resolveNextStrike != null && nextStrike < hits &&
                        time >= _active.StrikeTime(nextStrike, hits) - .000001f)
                    {
                        var result = resolveNextStrike(nextStrike++);
                        if (generation != _generation || !isActiveAndEnabled) yield break;
                        if (result.Accepted)
                        {
                            _active.AuthoredSequence.LastResolvedStrike = nextStrike - 1;
                            damage = result.Damage; critical = result.Critical; combo = result.Combo;
                            blocked = attacking && damage <= 0;
                            PlayCue(_active.StrikeCue(blocked, nextStrike - 1), skill, blocked ? 3 : 2, critical);
                            if (!blocked && !_muted) AevarethAudioDirector.DuckForImpact(critical ? .45f : .55f);
                            ShowFeedback(skill, target, layout, damage, critical, blocked, result.DebuffApplied);
                            sampledAt = Time.realtimeSinceStartupAsDouble;
                        }
                        else
                        {
                            // An early knockout has no later gameplay hits or impact accents.
                            nextStrike = hits;
                            if (_voices != null && _voices.Length > 2 && _voices[2] != null) _voices[2].Stop();
                        }
                    }
                    if (!recovered && time >= recoveryTime - .000001f)
                    {
                        recovered = true;
                        time = Mathf.Max(time, recoveryTime);
                        PlayCue(_active.RecoveryCue, skill, 4, false);
                    }
                    NormalizedTime = time;
                    SecondsUntilImpact = contacted ? 0f : Mathf.Max(0f, duration * contactTime - elapsed);
                    ApplyVoiceEnvelopes(_active.CanonicalTime(time));
                    ApplyChoreography(skill, _active.CanonicalTime(time), enemyCaster, attacking, critical, blocked);
                    ApplyContactCamera(attacking);
                    _active.Sample(from, to, time, _reducedMotion, blocked);
                    _layout?.ConstrainCinematicFrame(_caster, HasImpacted && !_reducedMotion &&
                        ContactCameraWeight(NormalizedTime, _active.ContactTime, _active.Duration, attacking) > 0f,
                        HasImpacted && attacking ? _target : null);
                    if (_feedback != null && contacted)
                    {
                        float recovery = Mathf.Clamp01((time - recoveryTime) / (1f - recoveryTime));
                        Color tint = _feedback.color;
                        tint.a = 1f - recovery;
                        _feedback.color = tint;
                        float rise = Mathf.SmoothStep(0f, 1f, (time - contactTime) / (1f - contactTime));
                        _feedback.rectTransform.anchoredPosition = _feedbackPosition +
                            Vector2.up * (_reducedMotion ? 0f : rise * 46f);
                        float pop = _reducedMotion ? 1f : 1f + (1f - Mathf.Clamp01((time - contactTime) / 0.15f)) * 0.2f;
                        _feedback.rectTransform.localScale = _feedbackPose.Scale * pop;
                    }
                    // Start the clock at cast admission, not at the host frame's beginning:
                    // scene activation/import work before this iterator must not prepay its phases.
                    yield return null;
                    // An external close, cancellation, or later cast may have cleared or
                    // replaced the active presentation while this iterator was suspended.
                    if (generation != _generation || !isActiveAndEnabled || _caster == null || _target == null ||
                        !_caster.gameObject.activeInHierarchy || !_target.gameObject.activeInHierarchy)
                        yield break;
                    double now = Time.realtimeSinceStartupAsDouble;
                    float delta = (float)System.Math.Max(0d, now - sampledAt);
                    sampledAt = now;
                    if (_reducedMotion && !authoredMultiHit) impactHold = 0f;
                    float held = Mathf.Min(impactHold, delta);
                    impactHold -= held;
                    // Never skip an authored phase on a slow frame. A large stall can
                    // otherwise jump past the entire cast, dropping its release and hit
                    // sounds and making the impact invisible. Sample each outstanding
                    // boundary in order instead of collapsing multiple cues into one frame.
                    float advanced = elapsed + delta - held;
                    if (!released) advanced = Mathf.Min(advanced, duration * releaseTime);
                    else if (!contacted) advanced = Mathf.Min(advanced, duration * contactTime);
                    else if (!recovered) advanced = Mathf.Min(advanced, duration * recoveryTime);
                    if (contacted && resolveNextStrike != null && nextStrike < hits)
                    {
                        float marker = duration * _active.StrikeTime(nextStrike, hits);
                        advanced = Mathf.Min(advanced, marker);
                    }
                    elapsed = advanced;
                }
            }
            finally
            {
                // A discarded older iterator must never reset a newer cast.
                if (generation == _generation) ResetPresentation();
            }
        }

        public void ResetPresentation()
        {
            _generation++;
            RestorePoses();
            if (IsPlaying && _feedback != null) _feedbackPose.Restore(_feedback.rectTransform);
            IsPlaying = false;
            HasImpacted = false;
            NormalizedTime = 0f;
            SecondsUntilImpact = float.PositiveInfinity;
            _caster = _target = null;
            _layout = null;
            StopVoices();
            if (_feedback != null) _feedback.gameObject.SetActive(false);
            foreach (BattleSkillPresentation instance in _instances.Values)
            {
                if (instance == null) continue;
                instance.ResetEffect();
                instance.gameObject.SetActive(false);
            }
            _active = null;
        }

        /// <summary>Shared arena motion is a brief contact accent, never a caster windup.</summary>
        public static float ContactCameraWeight(float time, float contactTime, float duration, bool attacking)
        {
            if (!attacking || time <= contactTime || time >= 1f) return 0f;
            float end = Mathf.Min(1f, contactTime + .24f / Mathf.Max(.01f, duration));
            float progress = Mathf.InverseLerp(contactTime, end, time);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .18f, progress)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.3f, 1f, progress)));
        }

        /// <summary>
        /// The authored Cinemachine/Timeline camera waits for attack contact,
        /// accents the hit, then returns smoothly. This is visual only; it never
        /// changes the battle clock, camera component, or portrait HUD.
        /// </summary>
        public static float CinematicCameraWeight(float time, float release, float contact,
            float recovery, bool attacking, bool authored)
        {
            time = Mathf.Clamp01(time);
            if (time <= 0f || time >= 1f) return 0f;
            if (!authored) return ContactCameraWeight(time, contact, 2.6f, attacking);
            // Shared framing must not move the waiting opponent during windup
            // or a self/support cast. Local caster anticipation remains authored.
            if (!attacking || time < contact) return 0f;
            float returnStart = Mathf.Max(contact + .02f, recovery);
            if (time <= returnStart) return attacking ? 1f : .52f;
            return (attacking ? 1f : .52f) *
                (1f-Mathf.SmoothStep(0f,1f,
                    Mathf.InverseLerp(returnStart,1f,time)));
        }

        private void ApplyContactCamera(bool attacking)
        {
            if (_reducedMotion) { _arenaPose.Restore(_arena); return; }
            bool authored = _active != null && _active.AuthoredSequence != null;
            float weight = authored ?
                CinematicCameraWeight(NormalizedTime, _active.ReleaseTime,
                    _active.ContactTime, _active.RecoveryTime, attacking, true) :
                HasImpacted ? ContactCameraWeight(NormalizedTime, _active.ContactTime,
                    _active.Duration, attacking) : 0f;
            if (weight <= 0f) { _arenaPose.Restore(_arena); return; }
            // Subtle 2D arena motion, not a separate rendering camera.
            // The pre-contact move never pushes a monster out of portrait framing.
            _arena.anchoredPosition = Vector2.Lerp(_arenaPose.Position,
                _arena.anchoredPosition, weight);
            _arena.localScale = Vector3.Lerp(_arenaPose.Scale,
                _arena.localScale, weight);
            _arena.localRotation = Quaternion.Slerp(_arenaPose.Rotation,
                _arena.localRotation, weight);
        }

        private void ApplyChoreography(BattleSkill skill, float time, bool enemyCaster, bool attacking, bool critical, bool blocked)
        {
            RestorePoses();
            if (_reducedMotion) return;
            if (_active.AuthoredSequence != null)
            {
                ApplySequenceChoreography(skill, enemyCaster, attacking, critical, blocked);
                return;
            }
            if (_active.CinematicProfile != null)
            {
                ApplyAuthoredChoreography(skill, time, enemyCaster, attacking, critical, blocked);
                return;
            }
            float charge = Mathf.Sin(Mathf.Clamp01(time / ReleaseTime) * Mathf.PI * 0.5f);
            float release = Mathf.Clamp01((time - ReleaseTime) / (ContactTime - ReleaseTime));
            float recovery = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((time - 0.64f) / 0.36f));
            float envelope = time < ReleaseTime ? charge : recovery;
            bool native = _active.NativeVfx != null;
            SkillVfxRecipe recipe = native ? _active.NativeVfx.Recipe : default;
            float push = !native ? .022f :
                recipe.Self ? .022f : recipe.Role == SkillRole.Direct ? .047f : .038f;
            _arena.localScale = _arenaPose.Scale * (1f + envelope * push * _active.CameraStrength);
            if (native)
            {
                float facing = enemyCaster ? -1f : 1f;
                _arena.localRotation = _arenaPose.Rotation * Quaternion.Euler(0, 0,
                    recipe.Tilt * facing * envelope);
                _arena.anchoredPosition += new Vector2(-facing * 11f, recipe.Self ? -4f : -8f) *
                    envelope * _active.CameraStrength;
            }
            if (_caster != null && time < ContactTime)
            {
                float windup = time < ReleaseTime ? charge : 1f - release;
                _caster.rectTransform.localScale = Vector3.Scale(_casterPose.Scale,
                    new Vector3(1f + windup * 0.025f, 1f - windup * 0.025f, 1f));
                if (native)
                {
                    float facing = enemyCaster ? -1f : 1f;
                    _caster.rectTransform.localRotation = _casterPose.Rotation * Quaternion.Euler(0, 0,
                        -facing * windup * (recipe.Role == SkillRole.Direct ? 3.5f : 1.8f));
                    _caster.rectTransform.anchoredPosition += recipe.Self ? Vector2.up * windup * 9f :
                        new Vector2(-facing * windup * 9f, 0);
                    _caster.color = Color.Lerp(_casterColor, recipe.Secondary, windup * .12f);
                }
            }
            if (skill.Kind == SkillKind.Direct && time >= ReleaseTime)
            {
                float travel = time < ContactTime ? Mathf.SmoothStep(0f, 1f, release) : recovery;
                _caster.rectTransform.anchoredPosition += _strikeDelta * travel;
            }
            ApplyReleaseMovement(skill, time, enemyCaster);
            if (time >= ContactTime && time < 0.68f && attacking)
            {
                float hit = Mathf.Clamp01((time - ContactTime) / 0.15f);
                float kick = Mathf.Cos(hit * Mathf.PI * 0.5f);
                float direction = enemyCaster ? -1f : 1f;
                // Impact shake belongs to the struck monster alone; the arena (and the attacker) stay put.
                _target.rectTransform.anchoredPosition += new Vector2(Mathf.Cos(hit * Mathf.PI * 5f) * 5f,
                    Mathf.Sin(hit * Mathf.PI * 3f) * 3f) * kick * (critical ? 1.35f : 1f) * _active.CameraStrength;
                _target.rectTransform.anchoredPosition += new Vector2((blocked ? 5f : critical ? 21f : 13f) * direction,
                    blocked ? 0f : 9f) * kick;
                // One brief local tint; no full-screen flash or time-scale change.
                _target.color = AevarethUiPreferences.ReducedFlash ? _targetColor :
                    Color.Lerp(_targetColor, BattleSkillGraphic.ElementColor(skill.Element), kick * 0.42f);
                if (native)
                {
                    float weight = 1f;
                    _target.rectTransform.localRotation = _targetPose.Rotation *
                        Quaternion.Euler(0, 0, -direction * (blocked ? 1f : 4f) * kick * weight);
                    _target.rectTransform.localScale = Vector3.Scale(_targetPose.Scale,
                        new Vector3(1f + kick * .035f, 1f - kick * .045f, 1f));
                    _target.rectTransform.anchoredPosition += new Vector2(Mathf.Sin(hit * 37f), Mathf.Cos(hit * 29f)) *
                        kick * (critical ? 5f : 2.5f) * recipe.Camera * weight;
                }
            }
            ApplyDirectStrikeDepth(skill, enemyCaster);
            if (_layout != null) _layout.SyncGrounding();
        }

        private void ApplySequenceChoreography(BattleSkill skill, bool enemyCaster, bool attacking, bool critical, bool blocked)
        {
            var score = _active.AuthoredSequence;
            float t = NormalizedTime, direction = enemyCaster ? -1 : 1;
            float strength = _active.CameraStrength;
            var cameraFrame = score.EvaluateCamera(t, _active.Duration, enemyCaster);
            _arena.localScale = _arenaPose.Scale *
                Mathf.Lerp(1f, Mathf.Clamp(cameraFrame.Zoom,.94f,1.13f),strength);
            _arena.anchoredPosition = _arenaPose.Position +
                Vector2.ClampMagnitude(cameraFrame.Pan,64f)*strength;
            _arena.localRotation = _arenaPose.Rotation *
                Quaternion.Euler(0,0,Mathf.Clamp(cameraFrame.Tilt,-1.5f,1.5f)*strength);
            // Once the target is reacting, the caster holds its at-contact pose instead of
            // continuing its own windup/recovery curve: an impact animation belongs to the
            // struck monster alone, so the attacker must not keep visibly moving alongside it.
            float casterTime = HasImpacted && attacking && !score.CasterAnimatesAfterContact ? _active.ContactTime : t;
            _caster.rectTransform.anchoredPosition += Vector2.up * score.CasterLift.Evaluate(casterTime) + _strikeDelta * score.CasterAdvance.Evaluate(casterTime);
            _caster.rectTransform.localRotation = _casterPose.Rotation * Quaternion.Euler(0, 0, score.CasterLean.Evaluate(casterTime) * direction);
            if (score.CasterOpacity != null)
            {
                var tint = _caster.color;
                tint.a = _casterColor.a * Mathf.Clamp01(score.CasterOpacity.Evaluate(casterTime));
                _caster.color = tint;
            }
            // Subtle animated anticipation is added to each existing bespoke
            // monster motion curve. It does not overwrite authored leaps or dashes.
            float chargePhase=Mathf.SmoothStep(0f,1f,
                Mathf.InverseLerp(0f,_active.ReleaseTime,casterTime)) *
                (1f-Mathf.SmoothStep(0f,1f,
                    Mathf.InverseLerp(_active.ReleaseTime,_active.ContactTime,casterTime)));
            float squeeze=skill.Kind==SkillKind.Direct?.024f:
                skill.Kind==SkillKind.Buff || skill.Kind==SkillKind.Shield?.012f:.017f;
            float anticipationX=1f+chargePhase*squeeze;
            float anticipationY=1f-chargePhase*squeeze*.8f;
            _caster.rectTransform.localScale=Vector3.Scale(_casterPose.Scale,
                new Vector3(
                    Mathf.Clamp(score.CasterScaleX.Evaluate(casterTime)*anticipationX,.85f,1.15f),
                    Mathf.Clamp(score.CasterScaleY.Evaluate(casterTime)*anticipationY,.85f,1.15f),1f));
            if (HasImpacted && attacking)
            {
                // Target pose is driven by the entire authored recoil curve.
                // Previously an extra .08-second kick clipped that curve before
                // the original impact animation finished playing.
                float kick = 1f-Mathf.SmoothStep(0,1,
                    Mathf.InverseLerp(_active.ContactTime,
                        Mathf.Min(1f,_active.ContactTime+.17f),t));
                if (score.AuthoredTargetReaction)
                {
                    float weight = blocked ? .18f : critical ? 1.2f : 1f;
                    _target.rectTransform.anchoredPosition += new Vector2(
                        direction * Mathf.Clamp(score.TargetRecoil.Evaluate(t) * weight, -64, 64),
                        Mathf.Clamp(score.TargetLift.Evaluate(t) * weight, 0, 48));
                    _target.rectTransform.localRotation = _targetPose.Rotation * Quaternion.Euler(0, 0,
                        Mathf.Clamp(score.TargetLean.Evaluate(t) * weight, -12, 12) * direction);
                    _target.rectTransform.localScale = Vector3.Scale(_targetPose.Scale, new Vector3(
                        Mathf.Clamp(1 + (score.TargetScaleX.Evaluate(t) - 1) * weight, .85f, 1.15f),
                        Mathf.Clamp(1 + (score.TargetScaleY.Evaluate(t) - 1) * weight, .85f, 1.15f), 1));
                }
                else _target.rectTransform.anchoredPosition += new Vector2(direction * (blocked ? 5 : critical ? 26 : 18), 4) * kick;
                float shake = Mathf.Clamp(score.CameraShake.Evaluate(t),0,7f) *
                    strength * (blocked ? .2f : critical ? 1.13f : 1f);
                // Deterministic bounded oscillation: no random camera jumps or
                // noise accumulation during hit-stop, even at low Android FPS.
                float phase = (t-_active.ContactTime)*_active.Duration*68f;
                _target.rectTransform.anchoredPosition +=
                    new Vector2(Mathf.Sin(phase)*direction,
                        Mathf.Sin(phase*.71f)*.65f)*shake;
                if (!AevarethUiPreferences.ReducedFlash) _target.color = Color.Lerp(_targetColor, BattleSkillGraphic.ElementColor(skill.Element), kick * .35f);
            }
            ApplyDirectStrikeDepth(skill, enemyCaster);
            if (_layout != null)
            {
                float targetLift = score.AuthoredTargetReaction && HasImpacted && attacking ?
                    Mathf.Clamp(score.TargetLift.Evaluate(t) * (blocked ? .18f : critical ? 1.2f : 1), 0, 48) : 0;
                _layout.SyncAirborneGrounding(_caster, score.CasterLift.Evaluate(casterTime), _target, targetLift);
            }
        }

        private void ApplyAuthoredChoreography(BattleSkill skill, float time, bool enemyCaster, bool attacking, bool critical, bool blocked)
        {
            SkillCinematicProfile profile = _active.CinematicProfile;
            SkillCinematicFrame frame = profile.Sample(time, enemyCaster, critical, false, AevarethUiPreferences.ReducedFlash);
            float strength = _active.CameraStrength;
            float direction = enemyCaster ? -1f : 1f;
            _arena.localScale = _arenaPose.Scale * (1f + (frame.Zoom - 1f) * strength);
            _arena.localRotation = _arenaPose.Rotation * Quaternion.Euler(0, 0, frame.Tilt * strength);
            _arena.anchoredPosition = _arenaPose.Position + frame.Pan * strength;
            bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            if (_caster != null && frame.Windup > 0f)
            {
                float windup = frame.Windup;
                _caster.rectTransform.localScale = Vector3.Scale(_casterPose.Scale, new Vector3(1f + windup * .023f, 1f - windup * .023f, 1f));
                _caster.rectTransform.localRotation = _casterPose.Rotation * Quaternion.Euler(0, 0, -direction * windup * (skill.Kind == SkillKind.Direct ? 3.2f : 1.5f));
                _caster.rectTransform.anchoredPosition += self ? Vector2.up * windup * 8f : Vector2.left * direction * windup * 8f;
                if (!AevarethUiPreferences.ReducedFlash) _caster.color = Color.Lerp(_casterColor, profile.SafeSecondary, windup * .075f);
            }
            if (_caster != null && skill.Kind == SkillKind.Direct && time >= ReleaseTime)
            {
                float travel = time < ContactTime ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ReleaseTime, ContactTime, time)) : frame.Recovery;
                _caster.rectTransform.anchoredPosition += _strikeDelta * travel;
            }
            ApplyReleaseMovement(skill, time, enemyCaster);
            if (attacking && frame.Impact > 0f && _target != null)
            {
                float hit = Mathf.InverseLerp(ContactTime, ContactTime + profile.ImpactDuration, time);
                float kick = frame.Impact;
                _target.rectTransform.anchoredPosition += new Vector2(Mathf.Cos(hit * Mathf.PI * 4f) * 4f, Mathf.Sin(hit * Mathf.PI * 3f) * 2.4f) * kick * strength;
                float fighterKick = Mathf.Min(1f, kick);
                _target.rectTransform.anchoredPosition += new Vector2(direction * (blocked ? 5f : critical ? 28f : 20f), blocked ? 0f : 9f) * fighterKick;
                _target.rectTransform.localRotation = _targetPose.Rotation * Quaternion.Euler(0, 0, -direction * (blocked ? 1f : 4f) * fighterKick);
                _target.rectTransform.localScale = Vector3.Scale(_targetPose.Scale, new Vector3(1f + fighterKick * .03f, 1f - fighterKick * .04f, 1f));
                if (!AevarethUiPreferences.ReducedFlash) _target.color = Color.Lerp(_targetColor, profile.SafePrimary, frame.AccentLight * 2f);
            }
            ApplyDirectStrikeDepth(skill, enemyCaster);
            if (_layout != null) _layout.SyncGrounding();
        }

        /// <summary>
        /// Direct attacks use the stage's perspective at their travelled ground depth.
        /// The authored pose curves, jumps and impact holds continue to own the movement and timing.
        /// </summary>
        private void ApplyDirectStrikeDepth(BattleSkill skill, bool enemyCaster)
        {
            if (skill.Kind != SkillKind.Direct || _caster == null || _reducedMotion || _strikeDelta.sqrMagnitude <= .0001f)
                return;

            Vector2 movement = _caster.rectTransform.anchoredPosition - _casterPose.Position;
            float factor;
            if (_layout != null && _layout.HasGroundPerspective && Mathf.Abs(_strikeDelta.x) > .001f)
            {
                float travelled = Mathf.Clamp01(movement.x / _strikeDelta.x);
                float start = enemyCaster ? _layout.EnemyGround.y : _layout.PlayerGround.y;
                factor = _layout.PerspectiveScaleAt(start + _strikeDelta.y * travelled) / _layout.PerspectiveScaleAt(start);
            }
            else
            {
                if (enemyCaster) return;
                float travelled = Mathf.Clamp01(Vector2.Dot(movement, _strikeDelta) / _strikeDelta.sqrMagnitude);
                float farScale = _layout != null ? _layout.DirectStrikeFarScale : BattleStageLayout.DefaultDirectStrikeFarScale;
                factor = Mathf.Lerp(1f, farScale, Mathf.SmoothStep(0f, 1f, travelled));
            }
            Vector3 current = _caster.rectTransform.localScale;
            _caster.rectTransform.localScale = new Vector3(current.x * factor, current.y * factor, current.z);
        }

        // Add a short, bounded follow-through to the authored windup and direct
        // lunge. The same canonical clock drives the release particles and sounds.
        // Motion stays within BattleStageLayout's existing silhouette envelope.
        private void ApplyReleaseMovement(BattleSkill skill, float time, bool enemyCaster)
        {
            if (_caster == null || time < ReleaseTime || time >= ContactTime) return;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ReleaseTime, ContactTime, time));
            float arc = Mathf.Sin(progress * Mathf.PI);
            float direction = enemyCaster ? -1f : 1f;
            bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            if (skill.Kind == SkillKind.Direct)
            {
                _caster.rectTransform.anchoredPosition += Vector2.up * (16f * arc);
                _caster.rectTransform.localRotation *= Quaternion.Euler(0f, 0f, direction * 2f * arc);
            }
            else if (self)
            {
                _caster.rectTransform.anchoredPosition += Vector2.up * (14f * arc);
                _caster.rectTransform.localScale = Vector3.Scale(_caster.rectTransform.localScale,
                    new Vector3(1f - .008f * arc, 1f + .008f * arc, 1f));
            }
            else
            {
                // Ranged casts recoil away from the target as the projectile leaves.
                _caster.rectTransform.anchoredPosition += new Vector2(-direction * 18f * arc, 0f);
                _caster.rectTransform.localRotation *= Quaternion.Euler(0f, 0f, direction * 1.5f * arc);
            }
        }

        private void PrepareFeedbackRoot(BattleStageLayout layout)
        {
            if (_feedback == null || layout == null || _arena == null || !(_arena.parent is RectTransform parent)) return;
            RectTransform rect = _feedback.rectTransform;
            Vector2 size = rect.rect.size;
            if (rect.parent != parent) rect.SetParent(parent, false);
            // Combat artwork may fit down to a much smaller arena. Readable impact
            // text belongs to the responsive UI space, with its own unit-scale pose.
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.one * .5f;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.SetAsLastSibling();
        }

        private static string ImpactFeedback(BattleSkill skill, int damage, bool critical, bool blocked, bool? debuffApplied)
        {
            if (blocked) return "BLOCK";
            if (skill.Kind == SkillKind.Shield) return "SHIELD";
            if (skill.Kind == SkillKind.Buff) return skill.Status == StatusKind.None ? string.Empty : skill.Status.ToString().ToUpperInvariant();
            if (skill.Kind != SkillKind.Debuff) return (critical ? "CRITICAL\n−" : "−") + Mathf.Max(0, damage);

            string label = string.Empty;
            if (debuffApplied == false) label = "RESIST";
            if (debuffApplied == true)
            {
                if (skill.Status != StatusKind.None) label = skill.Status.ToString().ToUpperInvariant();
                else if (skill.Effects != null && skill.Effects.Applies != ElementalCondition.None)
                    label = skill.Effects.Applies.ToString().ToUpperInvariant();
            }
            if (damage > 0) return (label.Length == 0 ? "−" : label + "\n−") + damage;
            return label;
        }

        private void ShowFeedback(BattleSkill skill, Image receiver, BattleStageLayout layout,
            int damage, bool critical, bool blocked, bool? debuffApplied)
        {
            if (_feedback == null) return;
            _feedback.text = ImpactFeedback(skill, damage, critical, blocked, debuffApplied);
            if (_feedback.text.Length == 0) { _feedback.gameObject.SetActive(false); return; }
            Color elementTint = BattleSkillGraphic.ElementColor(skill.Element);
            if (skill.Kind == SkillKind.Debuff && skill.Element == MapElement.Dark)
                elementTint = Color.Lerp(elementTint, Color.white, .72f);
            _feedback.color = blocked ? new Color(0.67f, 0.91f, 1f) : critical ? new Color(1f, 0.87f, 0.39f) : elementTint;
            Vector2 point = layout != null ? layout.VisualTop(receiver) : Center(receiver, null) + Vector2.up * 150f;
            RectTransform parent = _feedback.rectTransform.parent as RectTransform;
            bool onScreen = layout != null && parent != null && _arena != null && parent == _arena.parent;
            if (onScreen) point = layout.ProjectToParent(point, parent);
            if (receiver == _caster && _active != null && _active.AuthoredSequence != null)
            {
                float width = onScreen ? parent.rect.width : 1080f;
                point.x = Mathf.MoveTowards(point.x, width * .5f, width * _active.AuthoredSequence.SelfFeedbackInset);
            }
            if (onScreen)
            {
                // Reserve the complete pop/rise envelope even with reduced motion:
                // changing that preference during this cast cannot push text into HUD.
                Vector2 halfSize = _feedback.rectTransform.rect.size * .6f; // Maximum pop is 1.2.
                float left = Mathf.Min(parent.rect.width * .5f, halfSize.x + 16f);
                float right = Mathf.Max(left, parent.rect.width - halfSize.x - 16f);
                float bottom = 900f + halfSize.y;
                float top = Mathf.Max(bottom, parent.rect.height - 355f - halfSize.y - 46f);
                _feedback.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(point.x, left, right),
                    Mathf.Clamp(point.y + 32f, bottom, top));
            }
            else _feedback.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(point.x, 180f, 900f),
                    Mathf.Clamp(point.y + 32f, 930f, 1560f));
            _feedbackPosition = _feedback.rectTransform.anchoredPosition;
            _feedback.gameObject.SetActive(true);
        }

        private static Vector2 Center(Image image, BattleStageLayout layout) => layout != null ?
            layout.VisualCenter(image) : image.rectTransform.anchoredPosition + Vector2.up * 100f;

        public void PlaySkillCue(BattleSkill skill, int phase, bool critical = false)
        {
            if (skill == null || _catalog == null || phase < 0 || phase > 4) return;
            var presentation = _catalog.Find(skill.Id);
            if (presentation == null) return;
            PlayCue(phase == 4 ? presentation.RecoveryCue : presentation.Cue(phase), skill, phase, critical);
        }

        private void PlayCue(AudioClip clip, BattleSkill skill, int phase, bool critical)
        {
            if (_muted || _audio == null || clip == null) return;
            // If a custom background-loading clip missed the short prewarm window,
            // do not let Unity play it late against a different visual phase.
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            if (clip.loadState != AudioDataLoadState.Loaded) return;
            Vector2 mix = BattleSoundMix.Sample(skill, phase, critical);
            EnsureVoices();
            if(_voiceLevels==null)return;
            AudioSource voice = _voices[phase == 0 || phase == 4 ? 0 : phase == 1 ? 1 : 2];
            // A voice owns one phase, so its pitch never changes another phase already playing.
            voice.Stop();
            voice.pitch = mix.x;
            voice.clip = clip;
            voice.timeSamples = 0;
            int index = phase == 0 || phase == 4 ? 0 : phase == 1 ? 1 : 2;
            _voiceLevels[index] = _baseVoiceVolume * mix.y;
            _voicePhases[index] = phase;
            voice.volume = _voiceLevels[index] * _worldSfxVolume;
            voice.Play();
        }

        private static void RequestCueAudio(BattleSkillPresentation presentation)
        {
            for (int i = 0; i < 5; i++)
            {
                AudioClip clip = i == 4 ? presentation.RecoveryCue : presentation.Cue(i);
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            }
            AudioClip combo = presentation.ComboImpactCue;
            if (combo != null && combo.loadState == AudioDataLoadState.Unloaded) combo.LoadAudioData();
            foreach (var clip in presentation.ImpactStrikeCues)
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            foreach (var clip in presentation.BlockStrikeCues)
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }

        private static bool CueAudioIsLoading(BattleSkillPresentation presentation)
        {
            for (int i = 0; i < 5; i++)
            {
                AudioClip clip = i == 4 ? presentation.RecoveryCue : presentation.Cue(i);
                if (clip != null && clip.loadState == AudioDataLoadState.Loading) return true;
            }
            foreach (var clip in presentation.ImpactStrikeCues)
                if (clip != null && clip.loadState == AudioDataLoadState.Loading) return true;
            foreach (var clip in presentation.BlockStrikeCues)
                if (clip != null && clip.loadState == AudioDataLoadState.Loading) return true;
            return presentation.ComboImpactCue != null && presentation.ComboImpactCue.loadState == AudioDataLoadState.Loading;
        }

        private void EnsureVoices()
        {
            if(_voiceLevels!=null || _audio==null)return;
#if UNITY_EDITOR
            if(!Application.isPlaying && (_voices==null || _voices.Length!=3))AuthorVoices();
#endif
            if(_voices==null || _voices.Length!=3 || _voices[0]==null || _voices[1]==null || _voices[2]==null)
            {Debug.LogError("Battle cinematic requires its three authored audio voices.",this);return;}
            _baseVoiceVolume=_audio.volume;_voiceLevels=new float[3];_voicePhases=new[]{-1,-1,-1};
        }
#if UNITY_EDITOR
        public void AuthorVoices()
        {
            if(Application.isPlaying)throw new System.InvalidOperationException("Author skill voices outside Play Mode.");
            if(_audio==null)return;
            if(_voices!=null && _voices.Length==3 && _voices[0]!=null && _voices[1]!=null && _voices[2]!=null)return;
            _voices=new AudioSource[3];_voices[0]=_audio;
            for(int i=1;i<_voices.Length;i++)
            {
                var found=_audio.transform.Find("Skill audio voice "+i);
                var voice=found!=null?found.GetComponent<AudioSource>():null;
                if(voice==null){var child=new GameObject("Skill audio voice "+i);child.transform.SetParent(_audio.transform,false);voice=child.AddComponent<AudioSource>();}
                voice.playOnAwake=false;voice.loop=false;voice.spatialBlend=0;
                voice.outputAudioMixerGroup=_audio.outputAudioMixerGroup;voice.priority=_audio.priority;
                voice.ignoreListenerPause=_audio.ignoreListenerPause;voice.mute=_muted;_voices[i]=voice;
            }
        }
#endif

        private void ApplyVoiceEnvelopes(float canonicalTime)
        {
            if (_voices == null || _voicePhases == null) return;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i] == null) continue;
                // Preparation and release make room for the contact transient; impact owns its
                // independent voice through recovery, even when the recovery cue overlaps it.
                // Layered SFX: windup gives way to release, release ducks
                // as the contact transient lands, while the actual hit rings
                // through recovery. Never restart sounds during hit-stop.
                float gain = _voicePhases[i] == 0 ?
                    1f-Mathf.SmoothStep(0f,1f,
                        Mathf.InverseLerp(.24f,.53f,canonicalTime)) :
                    _voicePhases[i] == 1 ?
                    Mathf.Lerp(1f,.12f,Mathf.SmoothStep(0f,1f,
                        Mathf.InverseLerp(.49f,.65f,canonicalTime))) :
                    _voicePhases[i] == 2 || _voicePhases[i] == 3 ?
                    1f-.24f*Mathf.SmoothStep(0f,1f,
                        Mathf.InverseLerp(.72f,.95f,canonicalTime)) : 1f;
                _voices[i].volume = _voiceLevels[i] * gain * _worldSfxVolume;
            }
        }

        private void RefreshAudioPreferences()
        {
            _worldSfxVolume = AevarethUiPreferences.WorldSfxVolume;
            if (_persistPreferences && _muted != AevarethUiPreferences.Muted)
            {
                _muted = AevarethUiPreferences.Muted;
                SetVoiceMute(_muted);
                RefreshLabels();
            }
            if (IsPlaying && _active != null) ApplyVoiceEnvelopes(_active.CanonicalTime(NormalizedTime));
        }

        private void SetVoiceMute(bool value)
        {
            if (_audio != null) { _audio.mute = value; if (value) _audio.Stop(); }
            if (_voices == null) return;
            foreach (var voice in _voices)
                if (voice != null) { voice.mute = value; if (value) voice.Stop(); }
        }

        private void StopVoices()
        {
            if (_audio != null) { _audio.Stop(); _audio.pitch = 1; }
            if (_voices == null) return;
            foreach (var voice in _voices)
                if (voice != null) { voice.Stop(); voice.clip = null; voice.pitch = 1; }
            // Serialized voices exist before the first cue. Keep their authored gain until
            // EnsureVoices has captured it; the default runtime cache is not a mute policy.
            if (_audio != null && _voiceLevels != null) _audio.volume = _baseVoiceVolume;
        }

        private void RestorePoses()
        {
            if (!IsPlaying) return;
            if (_arena != null) _arenaPose.Restore(_arena);
            if (_caster != null)
            {
                _casterPose.Restore(_caster.rectTransform);
                _caster.color = _casterColor;
            }
            if (_target != null)
            {
                _targetPose.Restore(_target.rectTransform);
                _target.color = _targetColor;
            }
            if (_layout != null) _layout.SyncGrounding();
        }

        private void OnEnable()
        {
            if (_persistPreferences)
            {
                _muted = PlayerPrefs.GetInt(MutedPreference, 0) != 0;
                _reducedMotion = PlayerPrefs.GetInt(MotionPreference, 0) != 0;
            }
            AevarethUiPreferences.Changed += RefreshAudioPreferences;
            _worldSfxVolume = AevarethUiPreferences.WorldSfxVolume;
            SetVoiceMute(_muted);
            BindButtons();
            RefreshLabels();
        }

        private void OnDisable()
        {
            AevarethUiPreferences.Changed -= RefreshAudioPreferences;
            UnbindButtons();
            ResetPresentation();
        }

        private void BindButtons()
        {
            UnbindButtons();
            _boundMute = _muteButton;
            _boundMotion = _motionButton;
            if (_boundMute != null) _boundMute.onClick.AddListener(ToggleMute);
            if (_boundMotion != null) _boundMotion.onClick.AddListener(ToggleMotion);
        }

        private void UnbindButtons()
        {
            if (_boundMute != null) _boundMute.onClick.RemoveListener(ToggleMute);
            if (_boundMotion != null) _boundMotion.onClick.RemoveListener(ToggleMotion);
            _boundMute = _boundMotion = null;
        }

        private void ToggleMute() => Muted = !Muted;
        private void ToggleMotion() => ReducedMotion = !ReducedMotion;
        private void RefreshLabels()
        {
            if (_muteLabel != null) _muteLabel.text = _muted ? "SOUND: OFF" : "SOUND: ON";
            if (_motionLabel != null) _motionLabel.text = _reducedMotion ? "MOTION: REDUCED" : "MOTION: FULL";
        }

        private void SavePreference(string key, bool value)
        {
            if (!_persistPreferences || !Application.isPlaying) return;
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
        }

        private readonly struct Pose
        {
            internal readonly Vector2 Position;
            internal readonly Vector3 Scale;
            internal readonly Quaternion Rotation;
            internal Pose(RectTransform rect)
            {
                Position = rect.anchoredPosition;
                Scale = rect.localScale;
                Rotation = rect.localRotation;
            }
            internal void Restore(RectTransform rect)
            {
                rect.anchoredPosition = Position;
                rect.localScale = Scale;
                rect.localRotation = Rotation;
            }
        }
    }
}
