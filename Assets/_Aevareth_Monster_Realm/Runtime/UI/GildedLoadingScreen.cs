using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.UI
{
    /// <summary>Presentation for existing asynchronous scene transitions; never adds an artificial delay.</summary>
    public sealed class GildedLoadingScreen : MonoBehaviour
    {
        [SerializeField] private RectTransform _accent;
        private static GildedLoadingScreen _instance;
        private AsyncOperation _operation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        public static AsyncOperation LoadSceneAsync(string path, LoadSceneMode mode = LoadSceneMode.Single)
        {
            if (_instance != null && _instance._operation != null && !_instance._operation.isDone) return _instance._operation;
            GildedLoadingScreen overlay = Show();
            try
            {
                AsyncOperation operation = SceneManager.LoadSceneAsync(path, mode);
                if (overlay != null)
                {
                    overlay._operation = operation;
                    if (operation != null) operation.completed += overlay.Finished;
                    else Destroy(overlay.gameObject);
                }
                return operation;
            }
            catch { if (overlay != null) Destroy(overlay.gameObject); throw; }
        }

        public static AsyncOperation LoadSceneAsync(int index, LoadSceneMode mode = LoadSceneMode.Single) =>
            LoadSceneAsync(SceneUtility.GetScenePathByBuildIndex(index), mode);

        private static GildedLoadingScreen Show()
        {
            GameObject prefab = Resources.Load<GameObject>("Aevareth/UI/GildedLoading");
            if (prefab == null) return null;
            _instance = Instantiate(prefab).GetComponent<GildedLoadingScreen>();
            if (_instance != null) DontDestroyOnLoad(_instance.gameObject);
            return _instance;
        }
        private void Finished(AsyncOperation operation) => Destroy(gameObject);
        private void Update()
        {
            if (_accent != null && !AevarethUiPreferences.ReducedMotion)
                _accent.Rotate(0, 0, -Time.unscaledDeltaTime * 24f);
        }
        private void OnDestroy()
        {
            if (_operation != null) _operation.completed -= Finished;
            if (_instance == this) _instance = null;
        }
    }
}
