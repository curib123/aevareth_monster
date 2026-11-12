using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.UI
{
    /// <summary>Two music voices on the existing persistent UI root. Owns presentation only.</summary>
    [DisallowMultipleComponent]
    public sealed class AevarethAudioDirector : MonoBehaviour
    {
        [SerializeField] private AudioSource[] _voices = new AudioSource[2];
        private readonly string[] _voiceIds = new string[2];
        private readonly float[] _weights = new float[2];
        private readonly float[] _fromWeights = new float[2];
        private readonly float[] _gains = new float[2];
        private readonly bool[] _started = new bool[2];
        private GameMusicCatalog _catalog;
        private MusicContextResolver _resolver;
        private MusicContextResolver.Context _context;
        private Coroutine _loading;
        private string _requested = "";
        private int _target = -1;
        private float _fadeClock, _fadeOutSeconds, _fadeInSeconds = .5f, _duck = 1f, _volume, _preferenceClock;
        private bool _fadingOut;
        private bool _paused, _focusLost, _sourcesPaused, _muted, _observeScenes = true;
        public string RequestedCueId => _requested;
        public string CurrentCueId => _target >= 0 ? _voiceIds[_target] : "";
        public int VoiceCount => 2;

        public const float ImpactDuckAttack = .04f, ImpactDuckHold = .12f, ImpactDuckRelease = .32f;
        private static double _impactAt = double.NegativeInfinity;
        private static float _impactGain = 1f;
        /// <summary>Real time of the latest skill-impact duck.</summary>
        public static double LastImpactDuckAt => _impactAt;

        /// <summary>A damaging skill impact briefly lowers the music so the hit reads clearly, then restores it.
        /// Presentation only: it multiplies the music level for under half a second and changes nothing else.</summary>
        public static void DuckForImpact(float gain)
        {
            _impactAt = Time.realtimeSinceStartupAsDouble;
            _impactGain = Mathf.Clamp(gain, .4f, 1f);
        }

        /// <summary>Music gain `elapsed` seconds after an impact: a quick dip to `gain`, a short hold, a smooth return.</summary>
        public static float ImpactDuck(double elapsed, float gain)
        {
            if (elapsed < 0 || elapsed >= ImpactDuckAttack + ImpactDuckHold + ImpactDuckRelease) return 1f;
            float depth = elapsed < ImpactDuckAttack ? Mathf.SmoothStep(0f, 1f, (float)elapsed / ImpactDuckAttack) :
                elapsed < ImpactDuckAttack + ImpactDuckHold ? 1f :
                1f - Mathf.SmoothStep(0f, 1f, (float)(elapsed - ImpactDuckAttack - ImpactDuckHold) / ImpactDuckRelease);
            return Mathf.Lerp(1f, Mathf.Clamp(gain, .4f, 1f), depth);
        }

        private void Awake()
        {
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
                        _started[i] = false;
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
            var cue = _catalog.Find(cueId);
            var transition = MusicContextResolver.TransitionFor(cueId, cue);
            if (cueId.Length == 0 || cue == null)
            { BeginHandoff(-1, transition); return; }
            for (int i = 0; i < _voices.Length; i++)
                if (_voiceIds[i] == cueId && _voices[i].clip != null)
                { BeginHandoff(i, transition); return; }
            // Cancel an unstarted superseded melody and attenuate the old context while the stream loads.
            // A slow load can leave silence, but can never leave a wrong-context melody at full volume.
            BeginHandoff(-1, transition);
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
                bool resident = false;
                for (int i = 0; i < 2; i++)
                    if (_voiceIds[i] == id && _voices[i].clip != null)
                    { resident = true; break; }
                if (resident) break; // A reverted request retains its existing voice and playhead.
                var request = _catalog.LoadAsync(id);
                if (request == null) break;
                yield return request;
                if (!isActiveAndEnabled) break;
                if (id != _requested)
                { _catalog.ReleaseUnused(_voices[0].clip, _voices[1].clip, _requested); continue; }
                var clip = request.asset as AudioClip;
                if (clip == null) { BeginHandoff(-1, MusicContextResolver.TransitionFor("")); break; }
                // The desired bed may have reverted while a different load was in flight.
                bool alreadyPlaying = false;
                for (int i = 0; i < 2; i++)
                    if (_voiceIds[i] == id && _voices[i].clip != null)
                    { BeginHandoff(i, MusicContextResolver.TransitionFor(id, cue)); alreadyPlaying = true; break; }
                if (alreadyPlaying) break;
                StartCue(cue, clip);
                break;
            }
            _loading = null;
            _catalog.ReleaseUnused(_voices[0].clip, _voices[1].clip);
        }

        private void StartCue(GameMusicCatalog.Cue cue, AudioClip clip)
        {
            // Only an empty or silent armed voice is replaced. The audible voice fades before retirement.
            int index = _weights[0] <= _weights[1] ? 0 : 1;
            _voices[index].Stop(); _voices[index].clip = clip;
            _voices[index].loop = cue.loop; _voices[index].volume = 0f;
            _voiceIds[index] = cue.id; _gains[index] = cue.gain; _weights[index] = 0f;
            _started[index] = false;
            BeginHandoff(index, MusicContextResolver.TransitionFor(cue.id, cue));
            _catalog.ReleaseUnused(_voices[0].clip, _voices[1].clip);
        }

        private void BeginHandoff(int index, MusicContextResolver.Transition transition)
        {
            _target = index; _fadeClock = 0f; _fadingOut = false;
            _fadeOutSeconds = Mathf.Max(.01f, transition.FadeOutSeconds);
            _fadeInSeconds = Mathf.Max(.01f, transition.FadeInSeconds);
            for (int i = 0; i < 2; i++)
            {
                _fromWeights[i] = _weights[i];
                if (i == index) continue;
                if (_weights[i] > 0f) _fadingOut = true;
                else RetireVoice(i);
            }
        }

        private void RetireVoice(int index)
        {
            _voices[index].volume = 0f;
            _voices[index].Stop(); _voices[index].clip = null;
            _voiceIds[index] = null; _weights[index] = 0f; _started[index] = false;
        }

        private void StartIncoming()
        {
            if (_target < 0 || _started[_target] || _voices[_target].clip == null) return;
            var voice = _voices[_target];
            if (_voiceIds[_target] == MusicContextResolver.FirstJourney && _context.StorySeconds >= 0f)
                voice.time = Mathf.Clamp(_context.StorySeconds, 0f, Mathf.Max(0f, voice.clip.length - .02f));
            // Begin the first phrase only once it can be heard; never consume it during outgoing attenuation.
            voice.Play(); _started[_target] = true;
        }

        private void AdvanceMix(float delta)
        {
            ApplySuspension();
            if (!_sourcesPaused)
            {
                _fadeClock += Mathf.Max(0f, delta);
                if (_fadingOut)
                {
                    float outgoing = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_fadeClock / _fadeOutSeconds));
                    for (int i = 0; i < 2; i++)
                        if (i != _target) _weights[i] = _fromWeights[i] * (1f - outgoing);
                    if (_fadeClock >= _fadeOutSeconds)
                    {
                        for (int i = 0; i < 2; i++) if (i != _target) RetireVoice(i);
                        _fadingOut = false; _fadeClock -= _fadeOutSeconds;
                    }
                }
                if (!_fadingOut)
                {
                    StartIncoming();
                    float incoming = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_fadeClock / _fadeInSeconds));
                    if (_target >= 0) _weights[_target] = Mathf.Lerp(_fromWeights[_target], 1f, incoming);
                    if (incoming >= 1f) _catalog.ReleaseUnused(_voices[0].clip, _voices[1].clip, _requested);
                }
                if (_target >= 0 && _started[_target] && _voiceIds[_target] == MusicContextResolver.FirstJourney && _context.StorySeconds >= 0f)
                {
                    var voice = _voices[_target];
                    // Loading, skip/retry and mobile pauses follow the actual stationary prologue, not a second timer.
                    if (voice.clip != null && Mathf.Abs(voice.time - _context.StorySeconds) > .18f)
                        voice.time = Mathf.Clamp(_context.StorySeconds, 0f, Mathf.Max(0f, voice.clip.length - .02f));
                }
                _duck = Mathf.MoveTowards(_duck, Mathf.Clamp01(_context.DuckGain), delta / .4f);
            }
            ApplyVolumes();
        }

        private void ApplySuspension()
        {
            bool suspend = _paused || _focusLost || _context.Suspended;
            if (suspend == _sourcesPaused) return;
            _sourcesPaused = suspend;
            for (int i = 0; i < 2; i++)
            {
                var voice = _voices[i];
                if (voice == null || voice.clip == null || !_started[i]) continue;
                if (suspend) voice.Pause(); else voice.UnPause();
            }
        }
        private void ApplyVolumes()
        {
            float impact = ImpactDuck(Time.realtimeSinceStartupAsDouble - _impactAt, _impactGain);
            for (int i = 0; i < 2; i++)
                if (_voices[i] != null) _voices[i].volume = _muted ? 0f : _volume * _duck * impact * _weights[i] * _gains[i];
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
                _voiceIds[i] = null; _weights[i] = 0f; _fromWeights[i] = 0f; _started[i] = false;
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

        }
    }
}
