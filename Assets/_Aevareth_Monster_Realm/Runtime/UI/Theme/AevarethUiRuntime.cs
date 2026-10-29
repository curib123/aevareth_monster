using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Loads the shared presentation skin once; never owns gameplay or saves.</summary>
    [DisallowMultipleComponent]
    public sealed class AevarethUiRuntime : MonoBehaviour
    {
        public const string ThemeResource = "Aevareth/UI/AevarethUiTheme";
        public static AevarethUiTheme Theme { get; private set; }
        private static AevarethUiRuntime _instance;
        public static AevarethUiAudio Audio => _instance != null ? _instance._audio : null;
        public const string PresentationResource = "Aevareth/UI/PresentationRuntime";
        [SerializeField] private AevarethUiAudio _audio;
        [SerializeField] private NonSkillSfxPlayer _sfx;
        private bool _paused,_unfocused,_appliedMute;
        private float _listenerLevel;

        // Editor previews and explicit builders use the same generated theme as play mode.
        // Missing presentation assets never fall back to a retired UI asset directory.
        public static AevarethUiTheme ResolveTheme() => Theme != null ? Theme :
            Resources.Load<AevarethUiTheme>(ThemeResource);

        /// <summary>Called after the owning presenter has confirmed the actual outcome.</summary>
        public static void PlayCue(string id)
        {
            if (!Application.isPlaying || _instance == null || string.IsNullOrEmpty(id)) return;
            if (id.StartsWith("sfx_", System.StringComparison.Ordinal))
            {
                // A semantic event does not fall back to a raw click when its quiet cue is rate-limited.
                _instance._audio?.SuppressIncidental();_instance._sfx?.Play(id);
            }
            else if(_instance._audio!=null && _instance._audio.TryPlay(id) && _instance._audio.PlayingResult)
                _instance._sfx?.ProtectExternalResult(_instance._audio.CurrentCueSeconds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; Theme = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (_instance != null) return;
            Theme = Resources.Load<AevarethUiTheme>(ThemeResource);
            var prefab = Resources.Load<AevarethUiRuntime>(PresentationResource);
            if (prefab == null) { Debug.LogError("Missing authored presentation runtime prefab."); return; }
            Instantiate(prefab);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            _listenerLevel=AudioListener.volume;RefreshAudioPreferences();
            DontDestroyOnLoad(gameObject);
            if (Theme == null) Theme = ResolveTheme();
            _audio?.Configure(Theme);
            _sfx?.Configure();
            AevarethUiPreferences.Changed += RefreshAudioPreferences;
        }

        public static bool IsGameScreen(string name) => name == "Onboarding" || name == "Character Creation" ||
            name == "Starter Selection" || name == "Home" || name == "World Map" || name == "Battle";

        private void RefreshAudioPreferences()
        {
            _appliedMute=AevarethUiPreferences.Muted;
            // A listener gain gate also silences legacy one-shots and skill voices without changing their timing.
            AudioListener.volume=(_appliedMute||_paused||_unfocused)?0f:_listenerLevel;
            _audio?.RefreshPreferences();
        }
        private void LateUpdate()
        { if(_appliedMute!=AevarethUiPreferences.Muted)RefreshAudioPreferences(); }
        private void OnApplicationPause(bool paused) { _paused=paused; _audio?.SetPaused(_paused||_unfocused);RefreshAudioPreferences(); }
        private void OnApplicationFocus(bool focused) { _unfocused=!focused; _audio?.SetPaused(_paused||_unfocused);RefreshAudioPreferences(); }

        private void OnDestroy()
        {
            AevarethUiPreferences.Changed -= RefreshAudioPreferences;
            if (_instance == this) { AudioListener.volume=_listenerLevel;_instance = null; Theme = null; }
        }
    }
}
