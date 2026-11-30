using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Actual asynchronous progress with a short visual settle, shared by existing scene transitions.</summary>
    public sealed class GildedLoadingScreen : MonoBehaviour
    {
#if AEVARETH_ADVENTURE_PROFILE
        private double _profileStarted;
        private string _profileScene;
#endif
        [SerializeField] private RectTransform _accent;
        [SerializeField] private Image _progressFill;
        [SerializeField] private Text _progressLabel;
        [SerializeField] private RectTransform _progressMarker;
        [SerializeField] private CanvasGroup _fade;
        [Header("Wild battle iris")]
        [SerializeField] private BattleIrisGraphic _irisGraphic;
        [SerializeField] private CanvasGroup _irisFade, _irisLoadingGroup;
        [SerializeField] private GameObject _irisBackdrop;
        [SerializeField, Min(.05f)] private float _irisCloseSeconds = .5f, _irisOpenSeconds = .6f;
        [SerializeField, Min(0f)] private float _irisLoadingDelaySeconds = .8f;
        [SerializeField, Min(.05f)] private float _irisLoadingFadeSeconds = .15f, _irisReducedFadeSeconds = .15f;
        private static GildedLoadingScreen _instance;
        private static int _pendingSceneSetup;
        private static string _pendingBattleGuidance;
        private AsyncOperation _operation;
        private float _displayedProgress, _finishTime;
        private bool _completed;
        private int _lastPercent = -1;
        private enum IrisPhase { None, Closing, Waiting, Opening }
        private IrisPhase _irisPhase;
        private Color _irisElementColor;
        private bool _irisReducedMotion;
        private float _irisElapsed;
        public static bool IsVisible => _instance != null || _pendingSceneSetup > 0;
        public float DisplayedProgress => _displayedProgress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; _pendingSceneSetup = 0; _pendingBattleGuidance = null; }

        internal static void BeginSceneSetup() => _pendingSceneSetup++;
        internal static void EndSceneSetup() => _pendingSceneSetup = Mathf.Max(0, _pendingSceneSetup - 1);
        internal static void SetBattleGuidance(string text) => _pendingBattleGuidance = text;
        internal static string ConsumeBattleGuidance()
        {
            string text = _pendingBattleGuidance;
            _pendingBattleGuidance = null;
            return text ?? string.Empty;
        }

        public static AsyncOperation LoadSceneAsync(string path, LoadSceneMode mode = LoadSceneMode.Single)
        {
            if (_instance != null && _instance._operation != null && !_instance._operation.isDone) return _instance._operation;
            GildedLoadingScreen overlay = _instance != null ? _instance : Show();
            try
            {
                if (overlay != null) overlay.RestoreStandardPresentation();
#if AEVARETH_ADVENTURE_PROFILE
                if (overlay != null) { overlay._profileStarted = Core.AdventurePlaytestProfile.Now; overlay._profileScene = path; }
#endif
                AsyncOperation operation = SceneManager.LoadSceneAsync(path, mode);
                if (overlay != null) overlay.BindOperation(operation);
                return operation;
            }
            catch { if (overlay != null) Destroy(overlay.gameObject); throw; }
        }

        /// <summary>Closes before scene activation and opens only after the existing setup barrier completes.</summary>
        public static AsyncOperation LoadBattleIrisAsync(string path, MapElement element, LoadSceneMode mode = LoadSceneMode.Single)
        {
            if (_instance != null && _instance._operation != null && !_instance._operation.isDone) return _instance._operation;
            GildedLoadingScreen overlay = _instance != null ? _instance : Show();
            if (overlay == null || overlay._irisGraphic == null || overlay._irisFade == null ||
                overlay._irisLoadingGroup == null || overlay._irisBackdrop == null)
                return LoadSceneAsync(path, mode);
            try
            {
                overlay.PrepareIris(element);
#if AEVARETH_ADVENTURE_PROFILE
                overlay._profileStarted = Core.AdventurePlaytestProfile.Now;
                overlay._profileScene = path;
#endif
                AsyncOperation operation = SceneManager.LoadSceneAsync(path, mode);
                if (operation != null) operation.allowSceneActivation = false;
                overlay.BindOperation(operation);
                return operation;
            }
            catch { Destroy(overlay.gameObject); throw; }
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

        /// <summary>Takes a cover authored into the first scene as the shared one, so the first load is already on screen.</summary>
        internal static void Adopt(GildedLoadingScreen cover)
        {
            if (cover == null) return;
            if (_instance != null) { Destroy(cover.gameObject); return; }
            _instance = cover;
            DontDestroyOnLoad(cover.gameObject);
        }

        private void BindOperation(AsyncOperation operation)
        {
            if (_operation != null) _operation.completed -= Finished;
            _completed = false; _finishTime = 0; _displayedProgress = 0; _lastPercent = -1;
            if (_fade != null) _fade.alpha = 1;
            _operation = operation;
            if (operation != null) operation.completed += Finished;
            else Destroy(gameObject);
        }

        private void RestoreStandardPresentation()
        {
            _irisPhase = IrisPhase.None;
            if (_irisGraphic != null) _irisGraphic.gameObject.SetActive(false);
            if (_irisFade != null) _irisFade.alpha = 1f;
            if (_irisLoadingGroup != null) _irisLoadingGroup.alpha = 1f;
            if (_irisBackdrop != null)
            {
                _irisBackdrop.SetActive(true);
                var fade = _irisBackdrop.GetComponent<CanvasGroup>();
                if (fade != null) fade.alpha = 1f;
            }
        }

        // While the closed iris waits, the changing world scene fades in and out with the loading panel. The backdrop stands
        // above the iris in the prefab, so it stays hidden whenever the iris is open and the real scene must show through.
        private void SyncIrisBackdrop()
        {
            if (_irisBackdrop == null || _irisLoadingGroup == null) return;
            bool show = _irisLoadingGroup.alpha > 0f;
            if (_irisBackdrop.activeSelf != show) _irisBackdrop.SetActive(show);
            if (!show) return;
            var fade = _irisBackdrop.GetComponent<CanvasGroup>();
            if (fade != null) fade.alpha = _irisLoadingGroup.alpha;
        }

        private void PrepareIris(MapElement element)
        {
            _irisElementColor = MapElementGraphic.ElementColor(element);
            _irisReducedMotion = AevarethUiPreferences.ReducedMotion;
            _irisElapsed = 0f;
            _irisPhase = IrisPhase.Closing;
            _irisBackdrop.SetActive(false);
            _irisLoadingGroup.alpha = 0f;
            _irisGraphic.gameObject.SetActive(true);
            _irisFade.alpha = _irisReducedMotion ? 0f : 1f;
            _irisGraphic.SetFrame(_irisReducedMotion ? 0f : 1f, _irisElementColor);
        }

        private void Finished(AsyncOperation operation) => _completed = true;
        private void Update()
        {
            if (_accent != null && !AevarethUiPreferences.ReducedMotion)
                _accent.Rotate(0, 0, -Time.unscaledDeltaTime * 24f);
            if (_operation == null) return;
            // Never report completion before activation; 90% is Unity's preload boundary.
            float target = _completed || _operation.isDone ? 1 : Mathf.Min(.97f, _operation.progress / .9f);
            _displayedProgress = Mathf.MoveTowards(_displayedProgress, target, Time.unscaledDeltaTime * 3f);
            ApplyProgress(_displayedProgress);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (_irisPhase != IrisPhase.None) { UpdateIris(); return; }
            if (!_operation.isDone || _displayedProgress < 1 || _pendingSceneSetup > 0) return;
            _finishTime += Time.unscaledDeltaTime;
            if (_fade != null) _fade.alpha = 1 - Mathf.Clamp01(_finishTime / .18f);
            if (_finishTime >= .18f) Destroy(gameObject);
        }

        private void UpdateIris()
        {
            float delta = Time.unscaledDeltaTime;
            if (_irisPhase == IrisPhase.Closing)
            {
                _irisElapsed += delta;
                float duration = _irisReducedMotion ? _irisReducedFadeSeconds : _irisCloseSeconds;
                float t = Mathf.Clamp01(_irisElapsed / Mathf.Max(.05f, duration));
                if (_irisReducedMotion) _irisFade.alpha = Mathf.SmoothStep(0f, 1f, t);
                else _irisGraphic.SetFrame(1f - Mathf.SmoothStep(0f, 1f, t), _irisElementColor);
                if (t < 1f) return;
                _irisGraphic.SetFrame(0f, _irisElementColor);
                _irisFade.alpha = 1f;
                _irisElapsed = 0f;
                _irisPhase = IrisPhase.Waiting;
                if (!_operation.isDone) _operation.allowSceneActivation = true;
                return;
            }
            if (_irisPhase == IrisPhase.Waiting)
            {
                _irisElapsed += delta;
                bool ready = _operation.isDone && _displayedProgress >= 1f && _pendingSceneSetup == 0;
                float panelTarget = !ready && _irisElapsed >= _irisLoadingDelaySeconds ? 1f : 0f;
                _irisLoadingGroup.alpha = Mathf.MoveTowards(_irisLoadingGroup.alpha, panelTarget,
                    delta / Mathf.Max(.05f, _irisLoadingFadeSeconds));
                SyncIrisBackdrop();
                if (!ready || _irisLoadingGroup.alpha > 0f) return;
                _irisElapsed = 0f;
                _irisPhase = IrisPhase.Opening;
                return;
            }
            _irisElapsed += delta;
            float openDuration = _irisReducedMotion ? _irisReducedFadeSeconds : _irisOpenSeconds;
            float progress = Mathf.Clamp01(_irisElapsed / Mathf.Max(.05f, openDuration));
            if (_irisReducedMotion) _irisFade.alpha = 1f - Mathf.SmoothStep(0f, 1f, progress);
            else _irisGraphic.SetFrame(Mathf.SmoothStep(0f, 1f, progress), _irisElementColor);
            if (progress >= 1f) Destroy(gameObject);
        }

        private void SetPreviewProgress(float value) { _displayedProgress = Mathf.Clamp01(value); ApplyProgress(_displayedProgress); }
        private void ApplyProgress(float value)
        {
            if (_progressFill != null) _progressFill.fillAmount = value;
            int percent = Mathf.RoundToInt(value * 100);
            if (_progressLabel != null && percent != _lastPercent) { _progressLabel.text = "Loading · " + percent + "%"; _lastPercent = percent; }
            if (_progressMarker != null && _progressFill != null)
            {
                float width = ((RectTransform)_progressFill.transform.parent).rect.width;
                float phase = AevarethUiPreferences.ReducedMotion ? 1 : Mathf.Repeat(Time.unscaledTime * .65f, 1);
                _progressMarker.anchoredPosition = new Vector2(width * value * phase, 0);
                _progressMarker.gameObject.SetActive(value > 0);
            }
        }
        private void OnDestroy()
        {
#if AEVARETH_ADVENTURE_PROFILE
            if (_profileStarted > 0 && _operation != null && _operation.isDone)
                Core.AdventurePlaytestProfile.Record("scene-transition", _profileScene, _profileStarted);
#endif
            if (_operation != null)
            {
                _operation.completed -= Finished;
                // Do not strand Unity's global loading queue if this overlay is destroyed mid-close.
                if (!_operation.isDone && !_operation.allowSceneActivation) _operation.allowSceneActivation = true;
            }
            if (_instance == this)
            {
                _instance = null;
                var events = EventSystem.current;
                if (events != null && events.currentSelectedGameObject == null && events.firstSelectedGameObject != null)
                {
                    var first = events.firstSelectedGameObject.GetComponent<Selectable>();
                    if (first != null && first.IsActive() && first.IsInteractable()) events.SetSelectedGameObject(first.gameObject);
                }
            }
        }
    }
}
