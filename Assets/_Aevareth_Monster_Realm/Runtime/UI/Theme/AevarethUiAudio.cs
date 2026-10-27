using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>One bounded UI voice. Accepted results finish before incidental navigation cues.</summary>
    [DisallowMultipleComponent]
    public sealed class AevarethUiAudio : MonoBehaviour
    {
        [SerializeField] private AevarethUiTheme _theme;
        [SerializeField, HideInInspector] private AudioSource _voice;
        private int _priority;
        private bool _paused;
        private int _semanticFrame=-1;
        private float _protectedUntil,_incidentalAfter;
        private float _cueGain=1f;
        public bool PlayingResult=>_priority>=2 && _voice!=null && _voice.clip!=null;
        public float CurrentCueSeconds=>_voice!=null&&_voice.clip!=null?_voice.clip.length:0;

        public void Configure(AevarethUiTheme theme)
        {
            _theme = theme;
            EnsureVoice();
            RefreshPreferences();
        }

        public void Play(string id) => TryPlay(id);

        public bool TryPlay(string id)
        {
            if (!isActiveAndEnabled || _paused) return false;
            EnsureVoice();
            RefreshPreferences();
            if (_voice.mute || _voice.volume <= 0f) return false;

            AudioClip clip = _theme != null ? _theme.FindCue(id) : null;
            if (clip == null) return false;
            int priority = CuePriority(id);
            if(priority==0 && (_semanticFrame==Time.frameCount || Time.unscaledTime<_incidentalAfter))return false;
            if (_voice.clip != null && Time.unscaledTime < _protectedUntil && priority < _priority) return false;
            // Calibrated against the supplied OST; the user's UI preference still scales this linearly.
            _cueGain=priority>=2?.32f:.35f;
            _voice.volume=AevarethUiPreferences.UiVolume*_cueGain;
            if(priority==0)_incidentalAfter=Time.unscaledTime+.075f;
            _voice.Stop();
            _voice.clip = clip;
            _priority = priority;
            _protectedUntil = Time.unscaledTime + clip.length;
            _voice.Play();
            return true;
        }

        public void SuppressIncidental()
        {
            _semanticFrame=Time.frameCount;
            if(_priority==0 && _voice!=null) { _voice.Stop(); _voice.clip=null; _protectedUntil=0; }
        }

        public void SetPaused(bool paused)
        {
            _paused=paused;
            if(paused) { if(_voice!=null)_voice.Stop(); _priority=0; _protectedUntil=0; }
        }

        public void RefreshPreferences()
        {
            if (_voice == null) return;
            _voice.mute = AevarethUiPreferences.Muted;
            _voice.volume = AevarethUiPreferences.UiVolume*_cueGain;
            if (_voice.mute || _voice.volume <= 0f)
            {
                _voice.Stop();
                _voice.clip = null;
                _priority = 0;
                _protectedUntil = 0f;
            }
        }

        private void EnsureVoice()
        {
            if (_voice != null) return;
            // The private child prevents accidental reuse of a gameplay or music source.
            var child = new GameObject("UI Audio Voice");
            child.transform.SetParent(transform, false);
            _voice = child.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.loop = false;
            _voice.spatialBlend = 0f;
            _voice.dopplerLevel = 0f;
            _voice.priority = 160;
            _voice.ignoreListenerPause = true;
        }

        private void OnDisable()
        {
            if (_voice == null) return;
            _voice.Stop();
            _voice.clip = null;
            _priority = 0;
            _protectedUntil = 0f;_incidentalAfter=0;
        }

        private static int CuePriority(string id)
        {
            switch (id)
            {
                case "ui_error": return 3;
                case "ui_victory": case "ui_defeat": case "ui_capture_success": case "ui_capture_failure":
                case "ui_levelup": case "ui_quest": case "ui_purchase": case "ui_notification": return 2;
                case "ui_confirm": case "ui_item": case "ui_skill": case "ui_locked": return 1;
                default: return 0;
            }
        }

        private void OnDestroy()
        {
            if (_voice == null) return;
            if (Application.isPlaying) Destroy(_voice.gameObject);
            else DestroyImmediate(_voice.gameObject);
        }
    }
}
