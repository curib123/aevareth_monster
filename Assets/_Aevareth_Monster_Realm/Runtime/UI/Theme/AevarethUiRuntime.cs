using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.UI
{
    /// <summary>Loads the shared presentation skin once; never owns gameplay or saves.</summary>
    [DisallowMultipleComponent]
    public sealed class AevarethUiRuntime : MonoBehaviour
    {
        public const string ThemeResource = "Aevareth/UI/AevarethUiTheme";
        public static AevarethUiTheme Theme { get; private set; }
        private static AevarethUiRuntime _instance;
        private AevarethUiAudio _audio;

        // Editor previews and explicit builders use the same generated theme as play mode.
        // Missing presentation assets never fall back to a retired UI asset directory.
        public static AevarethUiTheme ResolveTheme() => Theme != null ? Theme :
            Resources.Load<AevarethUiTheme>(ThemeResource);

        /// <summary>Called after the owning presenter has confirmed the actual outcome.</summary>
        public static void PlayCue(string id)
        {
            if (Application.isPlaying && _instance != null && _instance._audio != null)
                _instance._audio.Play(id);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; Theme = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            if (_instance != null) return;
            Theme = Resources.Load<AevarethUiTheme>(ThemeResource);
            if (Theme == null) return; // Existing authored screens remain usable without the optional skin.
            new GameObject("Aevareth UI Presentation", typeof(AevarethUiRuntime));
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            DontDestroyOnLoad(gameObject);
            _audio = gameObject.AddComponent<AevarethUiAudio>();
            _audio.Configure(Theme);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsGameScreen(scene.name) || Theme == null) return;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                AevarethUiSkin.Apply(root.transform, Theme, _audio);
                if (scene.name != "Home") continue;
                foreach (HomeScreen home in root.GetComponentsInChildren<HomeScreen>(true))
                {
                    var settings = home.GetComponent<AevarethSettingsPanel>();
                    if (settings == null) settings = home.gameObject.AddComponent<AevarethSettingsPanel>();
                    settings.Configure(home, Theme, _audio);
                }
            }
        }

        public static bool IsGameScreen(string name) => name == "Onboarding" || name == "Character Creation" ||
            name == "Starter Selection" || name == "Home" || name == "World Map" || name == "Battle";

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) { _instance = null; Theme = null; }
        }
    }
}
