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
        private const string MutedPreference = "Aevareth.Presentation.Muted";
        private const string MotionPreference = "Aevareth.Presentation.ReducedMotion";
        private const float ReleaseTime = 0.27f;
        private const float ContactTime = 0.53f;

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
        private Color _casterColor;
        private Color _targetColor;
        private int _generation;
        private bool _muted;
        private bool _reducedMotion;
        private bool _persistPreferences = true;
        private Button _boundMute;
        private Button _boundMotion;

        public bool IsPlaying { get; private set; }
        public float NormalizedTime { get; private set; }
        public BattleSkillGraphic ActiveGraphic => _active != null ? _active.Graphic : null;
        public bool Muted
        {
            get => _muted;
            set
            {
                _muted = value;
                if (_audio != null)
                {
                    _audio.mute = value;
                    if (value) _audio.Stop();
                }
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
            BattleStageLayout layout, bool enemyCaster, int damage, bool critical)
        {
            ResetPresentation();
            if (!isActiveAndEnabled || skill == null || caster == null || target == null ||
                _arena == null || _effectRoot == null || _catalog == null) yield break;
            BattleSkillPresentation prefab = _catalog.Find(skill.Id);
            if (prefab == null) yield break;
            if (!_instances.TryGetValue(skill.Id, out _active) || _active == null)
            {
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
            _casterColor = caster.color;
            _targetColor = target.color;
            bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            bool attacking = skill.Kind == SkillKind.Ranged || skill.Kind == SkillKind.Direct ||
                skill.Kind == SkillKind.Debuff && skill.PowerPercent > 0;
            bool blocked = attacking && damage <= 0;
            Vector2 from = Center(caster, layout);
            Vector2 to = self ? from : Center(target, layout);
            _active.gameObject.SetActive(true);
            IsPlaying = true;
            int generation = _generation;
            float elapsed = 0f;
            float duration = _active.Duration;
            bool released = false;
            bool contacted = false;
            PlayCue(_active.Cue(0), skill.Kind);
            try
            {
                while (elapsed < duration)
                {
                    if (generation != _generation || !isActiveAndEnabled || _caster == null || _target == null)
                        yield break;
                    float time = Mathf.Clamp01(elapsed / duration);
                    NormalizedTime = time;
                    if (!released && time >= ReleaseTime)
                    {
                        released = true;
                        PlayCue(_active.Cue(1), skill.Kind);
                    }
                    if (!contacted && time >= ContactTime)
                    {
                        contacted = true;
                        PlayCue(_active.Cue(blocked ? 3 : 2), skill.Kind);
                        ShowFeedback(skill, self ? caster : target, layout, damage, critical, blocked);
                    }
                    _active.Sample(from, to, time, _reducedMotion, blocked);
                    ApplyChoreography(skill, time, enemyCaster, attacking, critical);
                    if (_feedback != null && contacted)
                    {
                        float recovery = Mathf.Clamp01((time - 0.65f) / 0.35f);
                        Color tint = _feedback.color;
                        tint.a = 1f - recovery;
                        _feedback.color = tint;
                    }
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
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
            IsPlaying = false;
            NormalizedTime = 0f;
            _caster = _target = null;
            _layout = null;
            if (_audio != null)
            {
                _audio.Stop();
                _audio.pitch = 1f;
            }
            if (_feedback != null) _feedback.gameObject.SetActive(false);
            foreach (BattleSkillPresentation instance in _instances.Values)
            {
                if (instance == null) continue;
                instance.ResetEffect();
                instance.gameObject.SetActive(false);
            }
            _active = null;
        }

        private void ApplyChoreography(BattleSkill skill, float time, bool enemyCaster, bool attacking, bool critical)
        {
            RestorePoses();
            if (_reducedMotion) return;
            float charge = Mathf.Sin(Mathf.Clamp01(time / ReleaseTime) * Mathf.PI * 0.5f);
            float release = Mathf.Clamp01((time - ReleaseTime) / (ContactTime - ReleaseTime));
            float recovery = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((time - 0.64f) / 0.36f));
            float envelope = time < ReleaseTime ? charge : recovery;
            _arena.localScale = _arenaPose.Scale * (1f + envelope * 0.022f);
            if (_caster != null && time < ContactTime)
            {
                float windup = time < ReleaseTime ? charge : 1f - release;
                _caster.rectTransform.localScale = Vector3.Scale(_casterPose.Scale,
                    new Vector3(1f + windup * 0.025f, 1f - windup * 0.025f, 1f));
                if (skill.Kind == SkillKind.Direct && time >= ReleaseTime)
                {
                    Vector2 direction = (_targetPose.Position - _casterPose.Position).normalized;
                    _caster.rectTransform.anchoredPosition += direction * Mathf.Sin(release * Mathf.PI * 0.72f) * 105f;
                }
            }
            if (time >= ContactTime && time < 0.64f && attacking)
            {
                float hit = Mathf.Clamp01((time - ContactTime) / 0.11f);
                float kick = Mathf.Sin(hit * Mathf.PI);
                float direction = enemyCaster ? -1f : 1f;
                _arena.anchoredPosition += new Vector2(Mathf.Sin(hit * Mathf.PI * 4f) * 5f,
                    Mathf.Sin(hit * Mathf.PI * 2f) * 3f) * (critical ? 1.35f : 1f);
                _target.rectTransform.anchoredPosition += new Vector2(14f * direction, 5f) * kick;
                // One brief local tint; no full-screen flash or time-scale change.
                _target.color = Color.Lerp(_targetColor, BattleSkillGraphic.ElementColor(skill.Element), kick * 0.42f);
            }
            if (_caster != null && skill.Kind == SkillKind.Direct && time >= ContactTime)
            {
                Vector2 direction = (_targetPose.Position - _casterPose.Position).normalized;
                _caster.rectTransform.anchoredPosition += direction * 85f * recovery;
            }
            if (_layout != null) _layout.SyncGrounding();
        }

        private void ShowFeedback(BattleSkill skill, Image receiver, BattleStageLayout layout,
            int damage, bool critical, bool blocked)
        {
            if (_feedback == null) return;
            string text = skill.Kind == SkillKind.Shield ? "SHIELD" : skill.Kind == SkillKind.Buff ?
                skill.Status.ToString().ToUpperInvariant() :
                skill.Kind == SkillKind.Debuff ? skill.Status.ToString().ToUpperInvariant() +
                    (damage > 0 ? "\n−" + damage : string.Empty) :
                blocked ? "BLOCK" : critical ? "CRITICAL\n−" + Mathf.Max(0, damage) : "−" + Mathf.Max(0, damage);
            _feedback.text = text;
            _feedback.color = blocked ? new Color(0.67f, 0.91f, 1f) : critical ? new Color(1f, 0.87f, 0.39f) :
                BattleSkillGraphic.ElementColor(skill.Element);
            Vector2 point = layout != null ? layout.VisualTop(receiver) : Center(receiver, null) + Vector2.up * 150f;
            _feedback.rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(point.x, 180f, 900f),
                Mathf.Clamp(point.y + 32f, 930f, 1560f));
            _feedback.gameObject.SetActive(true);
        }

        private static Vector2 Center(Image image, BattleStageLayout layout) => layout != null ?
            layout.VisualCenter(image) : image.rectTransform.anchoredPosition + Vector2.up * 100f;

        private void PlayCue(AudioClip clip, SkillKind kind)
        {
            if (_muted || _audio == null || clip == null) return;
            _audio.pitch = kind == SkillKind.Direct ? 0.93f : kind == SkillKind.Shield ? 1.08f : 1f;
            _audio.PlayOneShot(clip, 0.6f);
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
            if (_audio != null) _audio.mute = _muted;
            BindButtons();
            RefreshLabels();
        }

        private void OnDisable()
        {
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
            private readonly Quaternion _rotation;
            internal Pose(RectTransform rect)
            {
                Position = rect.anchoredPosition;
                Scale = rect.localScale;
                _rotation = rect.localRotation;
            }
            internal void Restore(RectTransform rect)
            {
                rect.anchoredPosition = Position;
                rect.localScale = Scale;
                rect.localRotation = _rotation;
            }
        }
    }
}
