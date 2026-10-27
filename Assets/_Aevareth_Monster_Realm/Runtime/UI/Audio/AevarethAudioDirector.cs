using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.UI
{
    /// <summary>Two music voices on the existing persistent UI root. Owns presentation only.</summary>
    [DisallowMultipleComponent]
    public sealed class AevarethAudioDirector : MonoBehaviour
    {
        private readonly AudioSource[] _voices = new AudioSource[2];
        private readonly string[] _voiceIds = new string[2];
        private readonly float[] _weights = new float[2];
        private readonly float[] _fromWeights = new float[2];
        private readonly float[] _gains = new float[2];
        private GameMusicCatalog _catalog;
        private MusicContextResolver _resolver;
        private MusicContextResolver.Context _context;
        private Coroutine _loading;
        private string _requested = "";
        private int _target = -1;
        private float _fadeClock, _fadeDuration = 1.6f, _duck = 1f, _volume, _preferenceClock;
        private bool _paused, _focusLost, _sourcesPaused, _muted, _observeScenes = true;
        public string RequestedCueId => _requested;
        public string CurrentCueId => _target >= 0 ? _voiceIds[_target] : "";
        public int VoiceCount => 2;

        private void Awake()
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                // Child ownership keeps these sources separate from existing UI/skill voices.
                var voice = new GameObject(i == 0 ? "Music A" : "Music B");
                voice.transform.SetParent(transform, false);
                _voices[i] = voice.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false; _voices[i].spatialBlend = 0f;
                _voices[i].priority = 128; _voices[i].volume = 0f;
            }
            _catalog = GameMusicCatalog.Load();
            _resolver = new MusicContextResolver();
            RefreshPreferences();
        }

        /// <summary>Optional explicit catalog for an audition/test host, without creating another manager.</summary>
        public void Configure(GameMusicCatalog catalog, bool observeScenes = true)
        {
            StopPlayback();
            _catalog?.Dispose();
            _catalog = catalog ?? GameMusicCatalog.Parse(null);
            _observeScenes = observeScenes;
            if (observeScenes) _resolver.ObserveScene(SceneManager.GetActiveScene());
        }

        private void OnEnable()
        {
            AevarethUiPreferences.Changed += RefreshPreferences;
            SceneManager.activeSceneChanged += OnSceneChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;
            _resolver?.ObserveScene(SceneManager.GetActiveScene());
            RefreshPreferences();
        }
        private void OnSceneChanged(Scene before, Scene after) => _resolver.ObserveScene(after);
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        { if (scene == SceneManager.GetActiveScene()) _resolver.ObserveScene(scene); }

        private void Update()
        {
            if (_observeScenes)
            {
                var state = _resolver.Capture();
                var context = _resolver.Resolve(state);
                // A brief loading screen retains the previous bed. The intro pauses with its visual clock.
                if (state.Loading && !state.IntroPlaying)
                    context = new MusicContextResolver.Context(_requested, .35f);
                SetContext(context);
            }
            _preferenceClock += Time.unscaledDeltaTime;
            if (_preferenceClock >= .25f) { _preferenceClock = 0f; RefreshPreferences(); }
            AdvanceMix(Time.unscaledDeltaTime);
        }

        public void RefreshPreferences()
        {
            _muted = AevarethUiPreferences.Muted;
            _volume = AevarethUiPreferences.MusicVolume;
            ApplyVolumes();
        }

        public void SetContext(MusicContextResolver.Context context)
        {
            if (_context.CueId == MusicContextResolver.FirstJourney && context.CueId != MusicContextResolver.FirstJourney)
            {
                // Continue, completion and save-recovery close the score with the visual presentation.
                // Do not let a slow incoming stream extend the score into the tutorial/field.
                for (int i = 0; i < 2; i++)
                    if (_voiceIds[i] == MusicContextResolver.FirstJourney)
                    {
                        _voices[i].Stop(); _voices[i].clip = null; _voiceIds[i] = null;
                        _weights[i] = 0f; _fromWeights[i] = 0f;
                        if (_target == i) _target = -1;
                    }
            }
            _context = context;
            RequestCue(context.CueId);
            ApplySuspension();
        }

        public void RequestCue(string cueId)
        {
            cueId = cueId ?? "";
            if (_requested == cueId) return;
            _requested = cueId;
            if (cueId.Length == 0 || _catalog.Find(cueId) == null)
            { BeginFade(-1, .65f); return; }
            for (int i = 0; i < _voices.Length; i++)
                if (_voiceIds[i] == cueId && _voices[i].clip != null)
                { BeginFade(i, cueId == MusicContextResolver.FirstJourney ? .2f : 1.6f); return; }
            // Unity requests cannot be cancelled. Serialize them and only accept the latest identity.
            if (_loading == null) _loading = StartCoroutine(LoadLatest());
        }

        private IEnumerator LoadLatest()
        {
            // Defer once so the coroutine handle is installed even for a cached/missing asset.
            yield return null;
            while (isActiveAndEnabled && !string.IsNullOrEmpty(_requested))
            {
                string id = _requested;
                var cue = _catalog.Find(id);
                var request = _catalog.LoadAsync(id);
                if (request == null) break;
                yield return request;
                if (!isActiveAndEnabled) break;
                if (id != _requested)
                { _catalog.ReleaseUnused(_voices[0].clip, _voices[1].clip, _requested); continue; }
                var clip = request.asset as AudioClip;
                if (clip == null) { BeginFade(-1, .65f); break; }
                // The desired bed may have reverted while a different load was in flight.
                bool alreadyPlaying = false;
                for (int i = 0; i < 2; i++)
                    if (_voiceIds[i] == id && _voices[i].clip != null)
                    { BeginFade(i, 1.6f); alreadyPlaying = true; break; }
                if (alreadyPlaying) break;
                StartCue(cue, clip);
                break;
            }
            _loading = null;
            _catalog.ReleaseUnused(_voices[0].clip, _voices[1].clip);
        }

        private void StartCue(GameMusicCatalog.Cue cue, AudioClip clip)
        {
            // A quick third request steals the quieter voice; the pool can never grow.
            int index = _weights[0] <= _weights[1] ? 0 : 1;
            _voices[index].Stop(); _voices[index].clip = clip;
            _voices[index].loop = cue.loop; _voices[index].volume = 0f;
            _voiceIds[index] = cue.id; _gains[index] = cue.gain; _weights[index] = 0f;
            if (cue.id == MusicContextResolver.FirstJourney && _context.StorySeconds >= 0f)
                _voices[index].time = Mathf.Clamp(_context.StorySeconds, 0f, Mathf.Max(0f, clip.length - .02f));
            _voices[index].Play();
            if (_sourcesPaused) _voices[index].Pause();
            BeginFade(index, cue.id == MusicContextResolver.FirstJourney ? .2f : 1.6f);
            _catalog.ReleaseUnused(_voices[0].clip, _voices[1].clip);
        }

        private void BeginFade(int index, float duration)
        {
            _target = index; _fadeClock = 0f; _fadeDuration = Mathf.Max(.01f, duration);
            for (int i = 0; i < 2; i++) _fromWeights[i] = _weights[i];
        }

        private void AdvanceMix(float delta)
        {
            ApplySuspension();
            if (!_sourcesPaused)
            {
                _fadeClock += Mathf.Max(0f, delta);
                float progress = Mathf.Clamp01(_fadeClock / _fadeDuration);
                for (int i = 0; i < 2; i++)
                {
                    _weights[i] = Mathf.Lerp(_fromWeights[i], i == _target ? 1f : 0f, progress);
                    if (progress >= 1f && i != _target && _voices[i].clip != null)
                    { _voices[i].Stop(); _voices[i].clip = null; _voiceIds[i] = null; }
                }
                if (_target >= 0 && _voiceIds[_target] == MusicContextResolver.FirstJourney && _context.StorySeconds >= 0f)
                {
                    var voice = _voices[_target];
                    // Loading, skip/retry and mobile pauses follow the actual stationary prologue, not a second timer.
                    if (voice.clip != null && Mathf.Abs(voice.time - _context.StorySeconds) > .18f)
                        voice.time = Mathf.Clamp(_context.StorySeconds, 0f, Mathf.Max(0f, voice.clip.length - .02f));
                }
                _duck = Mathf.MoveTowards(_duck, Mathf.Clamp01(_context.DuckGain), delta / .4f);
                if (progress >= 1f) _catalog.ReleaseUnused(_voices[0].clip, _voices[1].clip, _requested);
            }
            ApplyVolumes();
        }

        private void ApplySuspension()
        {
            bool suspend = _paused || _focusLost || _context.Suspended;
            if (suspend == _sourcesPaused) return;
            _sourcesPaused = suspend;
            foreach (var voice in _voices)
            {
                if (voice == null || voice.clip == null) continue;
                if (suspend) voice.Pause(); else voice.UnPause();
            }
        }
        private void ApplyVolumes()
        {
            for (int i = 0; i < 2; i++)
                if (_voices[i] != null) _voices[i].volume = _muted ? 0f : _volume * _duck * _weights[i] * _gains[i];
        }
        private void OnApplicationPause(bool paused) { _paused = paused; ApplySuspension(); }
        private void OnApplicationFocus(bool focused) { _focusLost = !focused; ApplySuspension(); }
        private void StopPlayback()
        {
            if (_loading != null) StopCoroutine(_loading);
            _loading = null; _requested = ""; _target = -1;
            for (int i = 0; i < 2; i++)
            {
                if (_voices[i] != null) { _voices[i].Stop(); _voices[i].clip = null; _voices[i].volume = 0f; }
                _voiceIds[i] = null; _weights[i] = 0f; _fromWeights[i] = 0f;
            }
        }
        private void OnDisable()
        {
            AevarethUiPreferences.Changed -= RefreshPreferences;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            StopPlayback();
            _catalog?.ReleaseAll();
        }
        private void OnDestroy()
        {
            _catalog?.Dispose();
            foreach (var voice in _voices) if (voice != null) Destroy(voice.gameObject);
        }
    }
}
