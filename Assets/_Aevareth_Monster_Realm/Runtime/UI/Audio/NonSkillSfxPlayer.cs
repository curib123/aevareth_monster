using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.UI
{
    [Serializable]
    public sealed class NonSkillSfxCue
    {
        public string id;
        public string resource;
        public bool ui;
        public int priority;
        public float gain = 1f;
        public float cooldown = .15f;
        [NonSerialized] public AudioClip clip;
    }

    [Serializable]
    public sealed class NonSkillSfxCatalog
    {
        public NonSkillSfxCue[] cues;
    }

    /// <summary>Bounded deterministic admission, independent of audio hardware and game state.</summary>
    public sealed class NonSkillSfxVoicePolicy
    {
        private readonly float[] _ends;
        private readonly int[] _priorities;
        private readonly Dictionary<string, float> _next = new Dictionary<string, float>(33);
        private float _incidentalAfter;
        public NonSkillSfxVoicePolicy(int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _ends = new float[capacity];
            _priorities = new int[capacity];
        }

        public bool TryAcquire(string id, int priority, float duration, float cooldown, float now, out int voice)
        {
            voice = -1;
            if (string.IsNullOrEmpty(id) || (_next.TryGetValue(id, out float next) && now < next) ||
                (priority == 0 && now < _incidentalAfter)) return false;
            for (int i = 0; i < _ends.Length; i++)
                if (_ends[i] <= now) { voice = i; break; }
            if (voice < 0)
            {
                // Never replace an equal/higher-priority result with another rapid tap.
                for (int i = 0; i < _ends.Length; i++)
                    if (_priorities[i] < priority &&
                        (voice < 0 || _priorities[i] < _priorities[voice] ||
                         (_priorities[i] == _priorities[voice] && _ends[i] < _ends[voice]))) voice = i;
            }
            if (voice < 0) return false;
            _ends[voice] = now + Mathf.Max(.01f, duration);
            _priorities[voice] = priority;
            _next[id] = now + Mathf.Max(.05f, cooldown);
            float protection = priority >= 2 ? Mathf.Min(duration, .35f) : priority == 1 ? .12f : .10f;
            _incidentalAfter = Mathf.Max(_incidentalAfter, now + protection);
            return true;
        }

        public void ProtectResult(float now, float seconds)
        {
            _incidentalAfter = Mathf.Max(_incidentalAfter, now + Mathf.Clamp(seconds, 0f, .75f));
        }

        public void Clear()
        {
            Array.Clear(_ends, 0, _ends.Length);
            Array.Clear(_priorities, 0, _priorities.Length);
            _next.Clear();
            _incidentalAfter = 0f;
        }
    }

    /// <summary>Short authored non-skill cues owned by the existing persistent presentation root.</summary>
    [DisallowMultipleComponent]
    public sealed class NonSkillSfxPlayer : MonoBehaviour
    {
        public const int VoiceLimit = 6;
        public const string CatalogResource = "Aevareth/Audio/NonSkillSfxCatalog";
        private readonly AudioSource[] _voices = new AudioSource[VoiceLimit];
        private readonly NonSkillSfxCue[] _playing = new NonSkillSfxCue[VoiceLimit];
        private readonly float[] _ends = new float[VoiceLimit];
        private readonly Dictionary<string, NonSkillSfxCue> _cues = new Dictionary<string, NonSkillSfxCue>(33);
        private readonly NonSkillSfxVoicePolicy _policy = new NonSkillSfxVoicePolicy(VoiceLimit);
        private bool _configured, _paused, _applicationPaused, _unfocused;
        private float _uiGain = 1f, _worldGain = .8f, _externalProtectedUntil;
        private bool Paused => _paused || _applicationPaused || _unfocused;

        public void Configure()
        {
            if (_configured) return;
            _configured = true;
            var source = Resources.Load<TextAsset>(CatalogResource);
            NonSkillSfxCatalog catalog = source != null ? JsonUtility.FromJson<NonSkillSfxCatalog>(source.text) : null;
            if (catalog?.cues != null)
                foreach (NonSkillSfxCue cue in catalog.cues)
                {
                    if (cue == null || string.IsNullOrEmpty(cue.id) || string.IsNullOrEmpty(cue.resource) || _cues.ContainsKey(cue.id)) continue;
                    cue.clip = Resources.Load<AudioClip>(cue.resource);
                    _cues.Add(cue.id, cue);
                }
            for (int i = 0; i < VoiceLimit; i++)
            {
                var child = new GameObject("Non-Skill SFX Voice " + (i + 1));
                child.transform.SetParent(transform, false);
                var voice = child.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.loop = false;
                voice.spatialBlend = 0f;
                voice.dopplerLevel = 0f;
                voice.priority = 150;
                _voices[i] = voice;
            }
            RefreshPreferences();
        }

        /// <summary>Call only after the presenter accepts an action. Unknown/missing cues safely stay silent.</summary>
        public bool Play(string id)
        {
            if (!isActiveAndEnabled || Paused || string.IsNullOrEmpty(id)) return false;
            Configure();
            // Refresh at an event boundary too: explicit preview hosts and legacy key writes may not raise lifecycle events.
            RefreshPreferences();
            if (AevarethUiPreferences.Muted || !_cues.TryGetValue(id, out NonSkillSfxCue cue) || cue.clip == null || Gain(cue) <= 0f) return false;
            if (!_policy.TryAcquire(id, cue.priority, cue.clip.length, cue.cooldown, Time.unscaledTime, out int index)) return false;
            AudioSource voice = _voices[index];
            voice.Stop();
            _playing[index] = cue;
            _ends[index] = Time.unscaledTime + cue.clip.length;
            voice.clip = cue.clip;
            ApplyMix();
            voice.mute = false;
            voice.priority = Mathf.Clamp(160 - cue.priority * 25, 0, 256);
            voice.Play();
            return true;
        }

        private float Gain(NonSkillSfxCue cue) => Mathf.Clamp01(cue.gain) * (cue.ui ? _uiGain : _worldGain);

        /// <summary>Call only after an existing legacy result voice actually starts. No extra earcon.</summary>
        public void ProtectExternalResult(float seconds = .35f)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            float duration = Mathf.Clamp(seconds, 0f, .75f);
            _externalProtectedUntil = Mathf.Max(_externalProtectedUntil, Time.unscaledTime + duration);
            _policy.ProtectResult(Time.unscaledTime, duration);
            ApplyMix();
        }

        private void Update() { if (_configured) ApplyMix(); }

        private void ApplyMix()
        {
            float now = Time.unscaledTime;
            int active = 0;
            bool result = now < _externalProtectedUntil;
            for (int i = 0; i < VoiceLimit; i++)
            {
                if (_playing[i] == null || _voices[i] == null || _ends[i] <= now) continue;
                active++;
                if (_playing[i].priority >= 2) result = true;
            }
            // Multiple accepted events share headroom instead of becoming a louder composite earcon.
            float headroom = 1f / Mathf.Sqrt(Mathf.Max(1, active));
            for (int i = 0; i < VoiceLimit; i++)
            {
                if (_playing[i] == null || _voices[i] == null) continue;
                _voices[i].volume = Gain(_playing[i]) * headroom *
                    (result && _playing[i].priority < 2 ? .28f : 1f);
            }
        }

        public void RefreshPreferences()
        {
            _uiGain = AevarethUiPreferences.UiVolume;
            _worldGain = AevarethUiPreferences.WorldSfxVolume;
            if (AevarethUiPreferences.Muted) { StopAll(); return; }
            for (int i = 0; i < VoiceLimit; i++)
            {
                if (_voices[i] == null || _playing[i] == null) continue;
                _voices[i].volume = Gain(_playing[i]);
                if (_voices[i].volume <= 0f) { _voices[i].Stop(); _voices[i].clip = null; _playing[i] = null; }
            }
            ApplyMix();
        }

        public void SetPaused(bool paused) { _paused = paused; if (Paused) StopAll(); }
        public void StopAll()
        {
            for (int i = 0; i < VoiceLimit; i++)
            {
                if (_voices[i] != null) { _voices[i].Stop(); _voices[i].clip = null; }
                _playing[i] = null;
                _ends[i] = 0f;
            }
            _externalProtectedUntil = 0f;
            _policy.Clear();
        }
        private void OnEnable() { AevarethUiPreferences.Changed += RefreshPreferences; RefreshPreferences(); }
        private void OnDisable() { AevarethUiPreferences.Changed -= RefreshPreferences; StopAll(); }
        private void OnApplicationPause(bool paused) { _applicationPaused = paused; if (Paused) StopAll(); }
        private void OnApplicationFocus(bool focus) { _unfocused = !focus; if (Paused) StopAll(); }
        private void OnDestroy()
        {
            for (int i = 0; i < VoiceLimit; i++)
            {
                if (_voices[i] == null) continue;
                if (Application.isPlaying) Destroy(_voices[i].gameObject);
                else DestroyImmediate(_voices[i].gameObject);
            }
        }
    }
}
