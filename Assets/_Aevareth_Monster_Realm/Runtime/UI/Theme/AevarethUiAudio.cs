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
        private float _protectedUntil;

        public void Configure(AevarethUiTheme theme)
        {
            _theme = theme;
            EnsureVoice();
            RefreshPreferences();
        }

        public void Play(string id)
        {
            if (!isActiveAndEnabled || _paused) return;
            EnsureVoice();
            RefreshPreferences();
            if (_voice.mute || _voice.volume <= 0f) return;

            AudioClip clip = _theme != null ? _theme.FindCue(id) : null;
            if (clip == null) return;
            int priority = CuePriority(id);
            if(priority==0 && _semanticFrame==Time.frameCount)return;
            if (_voice.clip != null && Time.unscaledTime < _protectedUntil && priority < _priority) return;
            _voice.Stop();
            _voice.clip = clip;
            _priority = priority;
            _protectedUntil = Time.unscaledTime + clip.length;
            _voice.Play();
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
            _voice.volume = AevarethUiPreferences.UiVolume;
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
            _protectedUntil = 0f;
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
