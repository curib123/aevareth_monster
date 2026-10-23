using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>One bounded UI voice. A newer cue replaces the previous cue.</summary>
    [DisallowMultipleComponent]
    public sealed class AevarethUiAudio : MonoBehaviour
    {
        [SerializeField] private AevarethUiTheme _theme;
        [SerializeField, HideInInspector] private AudioSource _voice;

        public void Configure(AevarethUiTheme theme)
        {
            _theme = theme;
            EnsureVoice();
            RefreshPreferences();
        }

        public void Play(string id)
        {
            if (!isActiveAndEnabled) return;
            EnsureVoice();
            RefreshPreferences();
            if (_voice.mute || _voice.volume <= 0f) return;

            AudioClip clip = _theme != null ? _theme.FindCue(id) : null;
            if (clip == null) return;
            _voice.Stop();
            _voice.clip = clip;
            _voice.Play();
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
        }

        private void OnDestroy()
        {
            if (_voice == null) return;
            if (Application.isPlaying) Destroy(_voice.gameObject);
            else DestroyImmediate(_voice.gameObject);
        }
    }
}
